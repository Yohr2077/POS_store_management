using System.Diagnostics;
using System.Net;
using System.Text.Json;
using Backend.Authorization;
using Backend.Models;
using Microsoft.EntityFrameworkCore;
using Xunit.Abstractions;

namespace Backend.Tests.SqlServer;

/// <summary>
/// Task 4-B..E: POS checkout concurrency on SQL Server through the real HTTP pipeline and
/// production services. Every scenario is repeated, each iteration on fresh, clearly named
/// test data (SQLT-/SqlTest- prefixes); committed test rows are kept, as in the other SQL
/// Server tests. A 500 or a SQL error 1205 fails the scenario. Per-scenario metrics are
/// written to the test output and appended to %TEMP%\baomart-task4-metrics.log.
/// </summary>
[Collection(SqlServerCollection.Name)]
public sealed class SqlServerCheckoutConcurrencyTests(ITestOutputHelper output)
{
    private static readonly string MetricsFile =
        Path.Combine(Path.GetTempPath(), "baomart-task4-metrics.log");

    [SqlServerFact]
    public async Task B00_CheckoutPersistsOrderPaymentAndSaleMovementOnSqlServer()
    {
        await using var host = await SqlServerTestHost.CreateAsync();
        var manager = await host.AddUserAsync(RoleAuthorizationPolicies.ManagerRole);
        var cashier = await host.AddUserAsync(RoleAuthorizationPolicies.CashierRole);
        var item = await CreateStockedProductAsync(host, manager, 4m);

        var outcome = await TimedAsync("checkout", () => CheckoutAsync(host, cashier, item.ProductId, 3m, "QR"));
        Assert.Equal(HttpStatusCode.Created, outcome.Status);
        using var json = JsonDocument.Parse(outcome.Body);
        var orderId = json.RootElement.GetProperty("salesOrderId").GetGuid();
        Assert.Matches("^BM-[0-9a-f]{32}$", json.RootElement.GetProperty("orderCode").GetString());

        using var detail = await host.SendAsync(HttpMethod.Get, $"/api/v1/sales/{orderId}", cashier.AccessToken);
        Assert.Equal(HttpStatusCode.OK, detail.StatusCode);
        using var detailJson = JsonDocument.Parse(await detail.Content.ReadAsStringAsync());
        Assert.Equal("QR", detailJson.RootElement.GetProperty("payment").GetProperty("paymentMethod").GetString());
        Assert.Equal(30m, detailJson.RootElement.GetProperty("totalAmount").GetDecimal());

        var snapshot = await SnapshotAsync(host, item.ProductId);
        Assert.Equal(1m, snapshot.TotalOnHand);
        Assert.Equal(1, snapshot.Orders);
        Assert.Equal(1, snapshot.Payments);
        Assert.Equal(3m, snapshot.SaleQuantity);
        AssertIntegrity(snapshot);
        Log($"B00 single checkout on SQL Server: {outcome.Status} in {outcome.Milliseconds} ms; {snapshot}");
    }

    [SqlServerFact]
    public async Task B01_TwoCheckoutsRacingForTheLastUnitSellItOnce()
    {
        const int iterations = 20;
        await using var host = await SqlServerTestHost.CreateAsync();
        var manager = await host.AddUserAsync(RoleAuthorizationPolicies.ManagerRole);
        var first = await host.AddUserAsync(RoleAuthorizationPolicies.CashierRole);
        var second = await host.AddUserAsync(RoleAuthorizationPolicies.CashierRole);
        var metrics = new ScenarioMetrics("B01 last unit, 2 concurrent checkouts", iterations);

        for (var iteration = 0; iteration < iterations; iteration++)
        {
            var item = await CreateStockedProductAsync(host, manager, 1m);
            var errorsBefore = host.Exceptions.All.Count;

            var outcomes = await RaceAsync(
                ("checkout-1", () => CheckoutAsync(host, first, item.ProductId, 1m)),
                ("checkout-2", () => CheckoutAsync(host, second, item.ProductId, 1m)));

            var snapshot = await SnapshotAsync(host, item.ProductId);
            metrics.Add(outcomes, host.Exceptions, errorsBefore, snapshot);
            Assert.Equal(1, outcomes.Count(outcome => outcome.Status == HttpStatusCode.Created));
            Assert.Equal(1, outcomes.Count(outcome => outcome.Status == HttpStatusCode.Conflict));
            Assert.Equal(0m, snapshot.TotalOnHand);
            Assert.Equal(1, snapshot.Orders);
            Assert.Equal(1, snapshot.Payments);
            Assert.Equal(1m, snapshot.SaleQuantity);
            AssertIntegrity(snapshot);
        }

        Finish(metrics, host);
    }

    [SqlServerFact]
    public async Task B02_EightCheckoutsRacingForFiveUnitsSellExactlyFive()
    {
        const int iterations = 5;
        const int buyers = 8;
        await using var host = await SqlServerTestHost.CreateAsync();
        var manager = await host.AddUserAsync(RoleAuthorizationPolicies.ManagerRole);
        var cashiers = new List<TestUser>();
        for (var index = 0; index < buyers; index++)
        {
            cashiers.Add(await host.AddUserAsync(RoleAuthorizationPolicies.CashierRole));
        }

        var metrics = new ScenarioMetrics($"B02 5 units, {buyers} concurrent checkouts of 1", iterations);
        for (var iteration = 0; iteration < iterations; iteration++)
        {
            var item = await CreateStockedProductAsync(host, manager, 5m);
            var errorsBefore = host.Exceptions.All.Count;

            var outcomes = await RaceAsync(cashiers
                .Select((cashier, index) => ($"checkout-{index + 1}",
                    (Func<Task<HttpResponseMessage>>)(() => CheckoutAsync(host, cashier, item.ProductId, 1m))))
                .ToArray());

            var snapshot = await SnapshotAsync(host, item.ProductId);
            metrics.Add(outcomes, host.Exceptions, errorsBefore, snapshot);
            Assert.Equal(5, outcomes.Count(outcome => outcome.Status == HttpStatusCode.Created));
            Assert.Equal(buyers - 5, outcomes.Count(outcome => outcome.Status == HttpStatusCode.Conflict));
            Assert.Equal(0m, snapshot.TotalOnHand);
            Assert.Equal(5, snapshot.Orders);
            Assert.Equal(5, snapshot.Payments);
            Assert.Equal(5m, snapshot.SaleQuantity);
            AssertIntegrity(snapshot);
        }

        Finish(metrics, host);
    }

    [SqlServerFact]
    public async Task C01_CheckoutRacingReceivingConfirmLosesNoUpdate()
    {
        const int iterations = 10;
        await using var host = await SqlServerTestHost.CreateAsync();
        var manager = await host.AddUserAsync(RoleAuthorizationPolicies.ManagerRole);
        var cashier = await host.AddUserAsync(RoleAuthorizationPolicies.CashierRole);
        var metrics = new ScenarioMetrics("C01 checkout of 6 vs confirm of +3 (initial 5)", iterations);

        for (var iteration = 0; iteration < iterations; iteration++)
        {
            var item = await CreateStockedProductAsync(host, manager, 5m);
            var draftId = await CreateDraftAsync(host, manager, item, 3m, "SQLT-RCV-B", null);
            var errorsBefore = host.Exceptions.All.Count;

            // 6 > 5: the sale succeeds only if it runs after the receipt is committed.
            var outcomes = await RaceAsync(
                ("checkout", () => CheckoutAsync(host, cashier, item.ProductId, 6m)),
                ("confirm", () => host.ConfirmAsync(manager.AccessToken, draftId)));

            var snapshot = await SnapshotAsync(host, item.ProductId);
            metrics.Add(outcomes, host.Exceptions, errorsBefore, snapshot);
            var checkout = outcomes.Single(outcome => outcome.Label == "checkout");
            Assert.Equal(HttpStatusCode.OK, outcomes.Single(outcome => outcome.Label == "confirm").Status);
            Assert.Contains(checkout.Status, new[] { HttpStatusCode.Created, HttpStatusCode.Conflict });
            var sold = checkout.Status == HttpStatusCode.Created ? 6m : 0m;
            Assert.Equal(8m, snapshot.ReceiptQuantity);
            Assert.Equal(2, snapshot.ReceiptMovements);
            Assert.Equal(sold, snapshot.SaleQuantity);
            Assert.Equal(8m - sold, snapshot.TotalOnHand);
            AssertIntegrity(snapshot);
        }

        Finish(metrics, host);
    }

    [SqlServerFact]
    public async Task C02_CheckoutWithEnoughStockRacingConfirmAlwaysSucceeds()
    {
        const int iterations = 10;
        await using var host = await SqlServerTestHost.CreateAsync();
        var manager = await host.AddUserAsync(RoleAuthorizationPolicies.ManagerRole);
        var cashier = await host.AddUserAsync(RoleAuthorizationPolicies.CashierRole);
        var metrics = new ScenarioMetrics("C02 checkout of 2 vs confirm of +3 (initial 5)", iterations);

        for (var iteration = 0; iteration < iterations; iteration++)
        {
            var item = await CreateStockedProductAsync(host, manager, 5m);
            var draftId = await CreateDraftAsync(host, manager, item, 3m, "SQLT-RCV-B", null);
            var errorsBefore = host.Exceptions.All.Count;

            var outcomes = await RaceAsync(
                ("checkout", () => CheckoutAsync(host, cashier, item.ProductId, 2m)),
                ("confirm", () => host.ConfirmAsync(manager.AccessToken, draftId)));

            var snapshot = await SnapshotAsync(host, item.ProductId);
            metrics.Add(outcomes, host.Exceptions, errorsBefore, snapshot);
            Assert.Equal(HttpStatusCode.Created, outcomes.Single(outcome => outcome.Label == "checkout").Status);
            Assert.Equal(HttpStatusCode.OK, outcomes.Single(outcome => outcome.Label == "confirm").Status);
            Assert.Equal(6m, snapshot.TotalOnHand);
            Assert.Equal(2m, snapshot.SaleQuantity);
            Assert.Equal(8m, snapshot.ReceiptQuantity);
            AssertIntegrity(snapshot);
        }

        Finish(metrics, host);
    }

    [SqlServerFact]
    public async Task D01_CheckoutRacingPriceUpdateUsesOneConsistentPrice()
    {
        const int iterations = 10;
        await using var host = await SqlServerTestHost.CreateAsync();
        var manager = await host.AddUserAsync(RoleAuthorizationPolicies.ManagerRole);
        var cashier = await host.AddUserAsync(RoleAuthorizationPolicies.CashierRole);
        var metrics = new ScenarioMetrics("D01 checkout vs product price 10 -> 20", iterations);

        for (var iteration = 0; iteration < iterations; iteration++)
        {
            var item = await CreateStockedProductAsync(host, manager, 10m);
            var update = await ProductUpdateBodyAsync(host, item.ProductId, sellingPrice: 20m);
            var errorsBefore = host.Exceptions.All.Count;

            var outcomes = await RaceAsync(
                ("checkout", () => CheckoutAsync(host, cashier, item.ProductId, 1m)),
                ("update-price", () => host.SendAsync(HttpMethod.Put, $"/api/v1/products/{item.ProductId}", manager.AccessToken, update)));

            var snapshot = await SnapshotAsync(host, item.ProductId);
            metrics.Add(outcomes, host.Exceptions, errorsBefore, snapshot);
            Assert.Equal(HttpStatusCode.Created, outcomes.Single(outcome => outcome.Label == "checkout").Status);
            Assert.Equal(HttpStatusCode.OK, outcomes.Single(outcome => outcome.Label == "update-price").Status);
            var line = Assert.Single(snapshot.Lines);
            Assert.Contains(line.UnitPrice, new[] { 10m, 20m });
            Assert.Equal(line.UnitPrice, line.LineTotal);
            Assert.Equal(9m, snapshot.TotalOnHand);
            AssertIntegrity(snapshot);
            metrics.Note($"unit price {line.UnitPrice}");
        }

        Finish(metrics, host);
    }

    [SqlServerFact]
    public async Task D02_CheckoutRacingDeactivationNeverSellsAnInactiveProduct()
    {
        const int iterations = 10;
        await using var host = await SqlServerTestHost.CreateAsync();
        var manager = await host.AddUserAsync(RoleAuthorizationPolicies.ManagerRole);
        var cashier = await host.AddUserAsync(RoleAuthorizationPolicies.CashierRole);
        var metrics = new ScenarioMetrics("D02 checkout vs product deactivation", iterations);

        for (var iteration = 0; iteration < iterations; iteration++)
        {
            var item = await CreateStockedProductAsync(host, manager, 10m);
            var errorsBefore = host.Exceptions.All.Count;

            var outcomes = await RaceAsync(
                ("checkout", () => CheckoutAsync(host, cashier, item.ProductId, 1m)),
                ("deactivate", () => host.SendAsync(HttpMethod.Patch, $"/api/v1/products/{item.ProductId}/status", manager.AccessToken, new { isActive = false })));

            var snapshot = await SnapshotAsync(host, item.ProductId);
            metrics.Add(outcomes, host.Exceptions, errorsBefore, snapshot);
            var checkout = outcomes.Single(outcome => outcome.Label == "checkout");
            Assert.Equal(HttpStatusCode.OK, outcomes.Single(outcome => outcome.Label == "deactivate").Status);
            Assert.False(await host.ReadAsync(db => db.Products.Where(p => p.ProductId == item.ProductId).Select(p => p.IsActive).SingleAsync()));
            if (checkout.Status == HttpStatusCode.Created)
            {
                Assert.Equal(1, snapshot.Orders);
                Assert.Equal(9m, snapshot.TotalOnHand);
            }
            else
            {
                Assert.Equal(HttpStatusCode.Conflict, checkout.Status);
                Assert.Contains("inactive", checkout.Title, StringComparison.OrdinalIgnoreCase);
                Assert.Equal(0, snapshot.Orders);
                Assert.Equal(10m, snapshot.TotalOnHand);
            }

            AssertIntegrity(snapshot);
            using var afterwards = await CheckoutAsync(host, cashier, item.ProductId, 1m);
            Assert.Equal(HttpStatusCode.Conflict, afterwards.StatusCode);
        }

        Finish(metrics, host);
    }

    [SqlServerFact]
    public async Task D03_CheckoutRacingCategoryMoveStaysConsistent()
    {
        const int iterations = 10;
        await using var host = await SqlServerTestHost.CreateAsync();
        var manager = await host.AddUserAsync(RoleAuthorizationPolicies.ManagerRole);
        var cashier = await host.AddUserAsync(RoleAuthorizationPolicies.CashierRole);
        var metrics = new ScenarioMetrics("D03 checkout vs product category move", iterations);

        for (var iteration = 0; iteration < iterations; iteration++)
        {
            var item = await CreateStockedProductAsync(host, manager, 10m);
            var targetCategory = await host.CreateCategoryAsync();
            var update = await ProductUpdateBodyAsync(host, item.ProductId, categoryId: targetCategory);
            var errorsBefore = host.Exceptions.All.Count;

            var outcomes = await RaceAsync(
                ("checkout", () => CheckoutAsync(host, cashier, item.ProductId, 1m)),
                ("move-category", () => host.SendAsync(HttpMethod.Put, $"/api/v1/products/{item.ProductId}", manager.AccessToken, update)));

            var snapshot = await SnapshotAsync(host, item.ProductId);
            metrics.Add(outcomes, host.Exceptions, errorsBefore, snapshot);
            var checkout = outcomes.Single(outcome => outcome.Label == "checkout");
            Assert.Equal(HttpStatusCode.OK, outcomes.Single(outcome => outcome.Label == "move-category").Status);
            Assert.Contains(checkout.Status, new[] { HttpStatusCode.Created, HttpStatusCode.Conflict });
            var sold = checkout.Status == HttpStatusCode.Created ? 1m : 0m;
            Assert.Equal(10m - sold, snapshot.TotalOnHand);
            Assert.Equal(sold, snapshot.SaleQuantity);
            AssertIntegrity(snapshot);
        }

        Finish(metrics, host);
    }

    [SqlServerFact]
    public async Task D04_CheckoutRacingExpiryRequirementNeverSellsANoExpiryLotUnderTheRequirement()
    {
        const int iterations = 10;
        await using var host = await SqlServerTestHost.CreateAsync();
        var manager = await host.AddUserAsync(RoleAuthorizationPolicies.ManagerRole);
        var cashier = await host.AddUserAsync(RoleAuthorizationPolicies.CashierRole);
        var metrics = new ScenarioMetrics("D04 checkout of the only no-expiry unit vs category RequiresExpiryDate=true", iterations);

        for (var iteration = 0; iteration < iterations; iteration++)
        {
            var item = await CreateStockedProductAsync(host, manager, 1m);
            var categoryName = await host.ReadAsync(db => db.Categories
                .Where(category => category.CategoryId == item.CategoryId)
                .Select(category => category.Name)
                .SingleAsync());
            var errorsBefore = host.Exceptions.All.Count;

            var outcomes = await RaceAsync(
                ("checkout", () => CheckoutAsync(host, cashier, item.ProductId, 1m)),
                ("require-expiry", () => host.SendAsync(HttpMethod.Put, $"/api/v1/categories/{item.CategoryId}", manager.AccessToken,
                    new { name = categoryName, description = (string?)null, requiresExpiryDate = true })));

            var snapshot = await SnapshotAsync(host, item.ProductId);
            metrics.Add(outcomes, host.Exceptions, errorsBefore, snapshot);
            var policy = outcomes.Single(outcome => outcome.Label == "require-expiry");
            Assert.Equal(HttpStatusCode.Created, outcomes.Single(outcome => outcome.Label == "checkout").Status);
            Assert.Contains(policy.Status, new[] { HttpStatusCode.OK, HttpStatusCode.Conflict });
            var requiresExpiry = await host.ReadAsync(db => db.Categories
                .Where(category => category.CategoryId == item.CategoryId)
                .Select(category => category.RequiresExpiryDate)
                .SingleAsync());
            Assert.Equal(policy.Status == HttpStatusCode.OK, requiresExpiry);
            // The only lot has no ExpiryDate; it may be sold only while the category does
            // not require expiry, so a successful requirement change must come after the sale.
            Assert.Equal(0m, snapshot.TotalOnHand);
            Assert.Equal(1m, snapshot.SaleQuantity);
            AssertIntegrity(snapshot);
            metrics.Note($"policy {(int)policy.Status}");
        }

        Finish(metrics, host);
    }

    private async Task<StockedProduct> CreateStockedProductAsync(
        SqlServerTestHost host,
        TestUser manager,
        decimal quantity)
    {
        var categoryId = await host.CreateCategoryAsync();
        var supplierId = await host.CreateSupplierAsync();
        var productId = await host.CreateProductAsync(categoryId);
        var item = new StockedProduct(categoryId, supplierId, productId);
        var receivingId = await CreateDraftAsync(host, manager, item, quantity, "SQLT-LOT-A", null);
        using var confirm = await host.ConfirmAsync(manager.AccessToken, receivingId);
        Assert.Equal(HttpStatusCode.OK, confirm.StatusCode);
        return item;
    }

    private static async Task<Guid> CreateDraftAsync(
        SqlServerTestHost host,
        TestUser manager,
        StockedProduct item,
        decimal quantity,
        string lotCode,
        DateOnly? expiryDate)
    {
        var (purchaseId, purchaseLineId) = await host.CreatePurchaseAsync(
            manager.AccessToken,
            item.SupplierId,
            item.ProductId,
            quantity);
        return await host.CreateDraftAndGetIdAsync(
            manager.AccessToken,
            purchaseId,
            purchaseLineId,
            quantity,
            lotCode,
            expiryDate);
    }

    private static Task<HttpResponseMessage> CheckoutAsync(
        SqlServerTestHost host,
        TestUser cashier,
        Guid productId,
        decimal quantity,
        string paymentMethod = "CASH")
    {
        return host.SendAsync(
            HttpMethod.Post,
            "/api/v1/sales/checkout",
            cashier.AccessToken,
            new { paymentMethod, lines = new[] { new { productId, quantity } } });
    }

    private static Task<object> ProductUpdateBodyAsync(
        SqlServerTestHost host,
        Guid productId,
        decimal? sellingPrice = null,
        Guid? categoryId = null)
    {
        return host.ReadAsync<object>(async db =>
        {
            var product = await db.Products.AsNoTracking().SingleAsync(item => item.ProductId == productId);
            return (object)new
            {
                sku = product.Sku,
                barcode = product.Barcode,
                name = product.Name,
                description = product.Description,
                unitName = product.UnitName,
                categoryId = categoryId ?? product.CategoryId,
                sellingPrice = sellingPrice ?? product.SellingPrice
            };
        });
    }

    private static async Task<Outcome[]> RaceAsync(
        params (string Label, Func<Task<HttpResponseMessage>> Send)[] operations)
    {
        var start = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var tasks = operations
            .Select(operation => Task.Run(async () =>
            {
                await start.Task;
                return await TimedAsync(operation.Label, operation.Send);
            }))
            .ToArray();
        start.SetResult();
        return await Task.WhenAll(tasks);
    }

    private static async Task<Outcome> TimedAsync(string label, Func<Task<HttpResponseMessage>> send)
    {
        var stopwatch = Stopwatch.StartNew();
        using var response = await send();
        var body = await response.Content.ReadAsStringAsync();
        stopwatch.Stop();
        string? title = null;
        if (!response.IsSuccessStatusCode && body.StartsWith('{'))
        {
            using var json = JsonDocument.Parse(body);
            title = json.RootElement.TryGetProperty("title", out var value) ? value.GetString() : null;
        }

        return new Outcome(label, response.StatusCode, stopwatch.ElapsedMilliseconds, title ?? string.Empty, body);
    }

    private static Task<Snapshot> SnapshotAsync(SqlServerTestHost host, Guid productId)
    {
        return host.ReadAsync(async db =>
        {
            var inventories = await db.Inventory.AsNoTracking()
                .Where(row => row.ProductId == productId)
                .ToListAsync();
            var movements = await db.StockMovements.AsNoTracking()
                .Where(row => row.ProductId == productId)
                .ToListAsync();
            var lines = await db.SalesOrderLines.AsNoTracking()
                .Where(line => line.ProductId == productId)
                .ToListAsync();
            var orderIds = lines.Select(line => line.SalesOrderId).Distinct().ToArray();
            var lineIds = lines.Select(line => line.SalesOrderLineId).ToArray();
            var orders = await db.SalesOrders.AsNoTracking()
                .Where(order => orderIds.Contains(order.SalesOrderId))
                .ToListAsync();
            var payments = await db.Payments.AsNoTracking()
                .Where(payment => orderIds.Contains(payment.SalesOrderId))
                .ToListAsync();
            var lineLots = await db.SalesOrderLineLots.AsNoTracking()
                .Where(allocation => lineIds.Contains(allocation.SalesOrderLineId))
                .ToListAsync();
            return new Snapshot(inventories, movements, lines, orders, payments, lineLots);
        });
    }

    /// <summary>Ledger, allocation and payment invariants for one product.</summary>
    private static void AssertIntegrity(Snapshot snapshot)
    {
        Assert.All(snapshot.Inventories, row => Assert.True(row.QuantityOnHand >= 0m, "negative inventory"));
        Assert.All(snapshot.Movements, movement => Assert.True(movement.QuantityChange > 0m));
        foreach (var row in snapshot.Inventories.Where(row => row.LotId is not null))
        {
            var receipts = snapshot.Movements
                .Where(movement => movement.LotId == row.LotId && movement.MovementType == StockMovementTypes.Receipt)
                .Sum(movement => movement.QuantityChange);
            var sales = snapshot.Movements
                .Where(movement => movement.LotId == row.LotId && movement.MovementType == StockMovementTypes.Sale)
                .Sum(movement => movement.QuantityChange);
            Assert.Equal(receipts - sales, row.QuantityOnHand);
        }

        Assert.Equal(
            snapshot.Movements.Count(movement => movement.MovementType == StockMovementTypes.Sale),
            snapshot.Movements
                .Where(movement => movement.MovementType == StockMovementTypes.Sale)
                .Select(movement => (movement.SalesOrderId, movement.LotId))
                .Distinct()
                .Count());
        foreach (var line in snapshot.Lines)
        {
            var allocations = snapshot.LineLots.Where(item => item.SalesOrderLineId == line.SalesOrderLineId).ToArray();
            Assert.Equal(line.Quantity, allocations.Sum(item => item.Quantity));
            foreach (var allocation in allocations)
            {
                var movement = Assert.Single(snapshot.Movements, item =>
                    item.SalesOrderId == line.SalesOrderId && item.LotId == allocation.LotId);
                Assert.Equal(allocation.Quantity, movement.QuantityChange);
            }
        }

        foreach (var order in snapshot.SalesOrders)
        {
            var payment = Assert.Single(snapshot.PaymentRows, item => item.SalesOrderId == order.SalesOrderId);
            Assert.Equal(order.TotalAmount, payment.Amount);
            Assert.Equal(SalesOrderStatuses.Completed, order.Status);
        }

        Assert.All(
            snapshot.Movements.Where(movement => movement.MovementType == StockMovementTypes.Sale),
            movement => Assert.Contains(snapshot.SalesOrders, order => order.SalesOrderId == movement.SalesOrderId));
    }

    private void Finish(ScenarioMetrics metrics, SqlServerTestHost host)
    {
        var summary = metrics.Summarize();
        Log(summary);
        if (host.Exceptions.All.Count > 0)
        {
            Log(host.Exceptions.Describe());
        }

        Assert.Equal(0, metrics.Deadlocks);
        Assert.Equal(0, metrics.ServerErrors);
    }

    private void Log(string text)
    {
        output.WriteLine(text);
        File.AppendAllText(MetricsFile, $"[{DateTimeOffset.Now:O}] {text}{Environment.NewLine}");
    }

    private sealed record StockedProduct(Guid CategoryId, Guid SupplierId, Guid ProductId);

    private sealed record Outcome(string Label, HttpStatusCode Status, long Milliseconds, string Title, string Body);

    private sealed record Snapshot(
        IReadOnlyList<Inventory> Inventories,
        IReadOnlyList<StockMovement> Movements,
        IReadOnlyList<SalesOrderLine> Lines,
        IReadOnlyList<SalesOrder> SalesOrders,
        IReadOnlyList<Payment> PaymentRows,
        IReadOnlyList<SalesOrderLineLot> LineLots)
    {
        public decimal TotalOnHand => Inventories.Sum(row => row.QuantityOnHand);

        public int Orders => SalesOrders.Count;

        public int Payments => PaymentRows.Count;

        public decimal SaleQuantity => Movements
            .Where(movement => movement.MovementType == StockMovementTypes.Sale)
            .Sum(movement => movement.QuantityChange);

        public decimal ReceiptQuantity => Movements
            .Where(movement => movement.MovementType == StockMovementTypes.Receipt)
            .Sum(movement => movement.QuantityChange);

        public int ReceiptMovements => Movements.Count(movement => movement.MovementType == StockMovementTypes.Receipt);

        public override string ToString() =>
            $"onHand={TotalOnHand} orders={Orders} payments={Payments} saleQty={SaleQuantity} "
            + $"receiptQty={ReceiptQuantity} saleRows={Movements.Count(m => m.MovementType == StockMovementTypes.Sale)} "
            + $"lineLots={LineLots.Count}";
    }

    private sealed class ScenarioMetrics(string name, int iterations)
    {
        private readonly List<Outcome> outcomes = [];
        private readonly List<int> sqlErrors = [];
        private readonly List<string> notes = [];
        private readonly List<string> finalStates = [];

        public int Deadlocks => sqlErrors.Count(number => number == 1205);

        public int ServerErrors => outcomes.Count(outcome => (int)outcome.Status >= 500);

        public void Add(Outcome[] iterationOutcomes, ExceptionRecorder recorder, int errorsBefore, Snapshot snapshot)
        {
            outcomes.AddRange(iterationOutcomes);
            foreach (var exception in recorder.All.Skip(errorsBefore))
            {
                sqlErrors.AddRange(ExceptionRecorder.SqlErrorNumbersOf(exception));
            }

            finalStates.Add(
                $"#{finalStates.Count + 1} [{string.Join(", ", iterationOutcomes.Select(o => $"{o.Label}={(int)o.Status}/{o.Milliseconds}ms"))}] {snapshot}");
        }

        public void Note(string note) => notes.Add(note);

        public string Summarize()
        {
            var lines = new List<string>
            {
                $"=== {name}: {iterations} iterations, {outcomes.Count} requests ==="
            };
            foreach (var group in outcomes.GroupBy(outcome => outcome.Label.Split('-')[0]).OrderBy(group => group.Key))
            {
                var statuses = string.Join(", ", group
                    .GroupBy(outcome => (int)outcome.Status)
                    .OrderBy(status => status.Key)
                    .Select(status => $"{status.Key} x{status.Count()}"));
                var times = group.Select(outcome => outcome.Milliseconds).ToArray();
                lines.Add($"  {group.Key}: {statuses}; ms min/avg/max = {times.Min()}/{times.Average():F0}/{times.Max()}");
            }

            var conflictTitles = outcomes
                .Where(outcome => outcome.Status == HttpStatusCode.Conflict)
                .GroupBy(outcome => outcome.Title)
                .Select(group => $"\"{group.Key}\" x{group.Count()}");
            lines.Add($"  409 titles: {string.Join("; ", conflictTitles)}");
            lines.Add($"  SQL error numbers: [{string.Join(", ", sqlErrors)}]; deadlocks (1205): {Deadlocks}; HTTP 5xx: {ServerErrors}");
            if (notes.Count > 0)
            {
                lines.Add($"  notes: {string.Join(", ", notes.GroupBy(note => note).Select(group => $"{group.Key} x{group.Count()}"))}");
            }

            lines.AddRange(finalStates.Select(state => $"  {state}"));
            return string.Join(Environment.NewLine, lines);
        }
    }
}
