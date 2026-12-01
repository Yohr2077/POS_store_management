using System.Data;
using System.Net;
using System.Text.Json;
using Backend.Authorization;
using Backend.Data;
using Backend.Models;
using Backend.Repositories;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Xunit.Abstractions;

namespace Backend.Tests.SqlServer;

/// <summary>
/// Task 2C-06 SQL Server integration and concurrency checks. Every test is skipped unless
/// BAOMART_SQLSERVER_TEST_CONNECTION points at a dedicated, pre-created test database
/// (see <see cref="SqlServerTestDatabase"/>). Tests only add uniquely named data.
/// </summary>
[Collection(SqlServerCollection.Name)]
public sealed class SqlServerConcurrencyTests(ITestOutputHelper output)
{
    private const int ConcurrentRequests = 4;

    // ---------------------------------------------------------------- TC-01

    [SqlServerFact]
    public async Task TC01_ConcurrentDraftsWithTheSameLotAndExpiryShareOneLot()
    {
        await using var host = await SqlServerTestHost.CreateAsync();
        var fixture = await CreateFixtureAsync(host);
        var expiry = FutureDate();
        var purchases = await CreatePurchasesAsync(host, fixture, ConcurrentRequests, 2m);

        var responses = await Task.WhenAll(purchases.Select((purchase, index) =>
            host.CreateDraftAsync(
                fixture.Manager.AccessToken,
                purchase.PurchaseId,
                purchase.PurchaseLineId,
                2m,
                index % 2 == 0 ? "Lot-Race" : "LOT-RACE",
                expiry)));

        Report(host, "TC-01 same expiry", responses);
        AssertStatuses(host, responses, HttpStatusCode.Created);
        var lots = await host.ReadAsync(db => db.InventoryLots
            .Where(lot => lot.ProductId == fixture.ProductId)
            .ToListAsync());
        var lot = Assert.Single(lots);
        Assert.Contains(lot.LotCode, new[] { "Lot-Race", "LOT-RACE" });
        Assert.Equal(
            ConcurrentRequests,
            await host.ReadAsync(db => db.ReceivingDetails.CountAsync(
                line => line.LotId == lot.LotId)));
    }

    [SqlServerFact]
    public async Task TC01_ConcurrentDraftsWithTheSameLotAndDifferentExpiryConflict()
    {
        await using var host = await SqlServerTestHost.CreateAsync();
        var fixture = await CreateFixtureAsync(host);
        var purchases = await CreatePurchasesAsync(host, fixture, 2, 2m);
        var expiries = new[] { FutureDate(), FutureDate().AddDays(7) };

        var responses = await Task.WhenAll(purchases.Select((purchase, index) =>
            host.CreateDraftAsync(
                fixture.Manager.AccessToken,
                purchase.PurchaseId,
                purchase.PurchaseLineId,
                2m,
                "LOT-EXPIRY-RACE",
                expiries[index])));

        Report(host, "TC-01 different expiry", responses);
        AssertNoUnexpectedServerErrors(host, responses);
        Assert.Single(responses, response => response.StatusCode == HttpStatusCode.Created);
        Assert.Single(responses, response => response.StatusCode == HttpStatusCode.Conflict);
        var winnerIndex = Array.FindIndex(
            responses,
            response => response.StatusCode == HttpStatusCode.Created);
        var lot = Assert.Single(await host.ReadAsync(db => db.InventoryLots
            .Where(item => item.ProductId == fixture.ProductId)
            .ToListAsync()));
        Assert.Equal(expiries[winnerIndex], lot.ExpiryDate);
    }

    /// <summary>
    /// Forces the unique-index race that the UPDLOCK lookup normally prevents, and checks
    /// the pieces FindOrCreateLotAsync depends on with a real SqlException.
    /// </summary>
    [SqlServerFact]
    public async Task TC01_LotIdentityUniqueViolationIsRecognisedAndLeavesTransactionUsable()
    {
        await using var host = await SqlServerTestHost.CreateAsync();
        var fixture = await CreateFixtureAsync(host);
        await using var winnerDb = host.CreateDbContext();
        await using var loserDb = host.CreateDbContext();

        await using var winnerTransaction = await winnerDb.Database.BeginTransactionAsync(
            IsolationLevel.ReadCommitted);
        winnerDb.InventoryLots.Add(NewLot(fixture, "Race-Unique"));
        await winnerDb.SaveChangesAsync();

        await using var loserTransaction = await loserDb.Database.BeginTransactionAsync(
            IsolationLevel.ReadCommitted);
        var losingLot = NewLot(fixture, "race-UNIQUE");
        loserDb.InventoryLots.Add(losingLot);
        var losingSave = loserDb.SaveChangesAsync();
        await winnerTransaction.CommitAsync();

        var exception = await Assert.ThrowsAsync<DbUpdateException>(() => losingSave);
        output.WriteLine($"SQL errors: {string.Join(",", ExceptionRecorder.SqlErrorNumbersOf(exception))}");
        output.WriteLine(exception.GetBaseException().Message);
        Assert.True(InventoryLotIdentityViolation.IsMatch(exception));
        Assert.True(new PurchasingRepository(loserDb).IsInventoryLotIdentityViolation(exception));
        Assert.Contains(ExceptionRecorder.SqlErrorNumbersOf(exception), number => number is 2601 or 2627);

        loserDb.Entry(losingLot).State = EntityState.Detached;
        // XACT_STATE() returns smallint: 1 = active and committable.
        var xactState = await loserDb.Database
            .SqlQueryRaw<short>("SELECT XACT_STATE() AS [Value]")
            .SingleAsync();
        Assert.Equal((short)1, xactState);
        var winner = await loserDb.InventoryLots.SingleAsync(lot =>
            lot.ProductId == fixture.ProductId
            && lot.SupplierId == fixture.SupplierId
            && lot.LotCode == "RACE-UNIQUE");
        Assert.Equal("Race-Unique", winner.LotCode);
        await loserTransaction.CommitAsync();
    }

    [SqlServerFact]
    public async Task TC01_UnrelatedUniqueViolationIsNotTreatedAsALotRace()
    {
        await using var host = await SqlServerTestHost.CreateAsync();
        var categoryId = await host.CreateCategoryAsync();
        await using var db = host.CreateDbContext();
        var name = await db.Categories
            .Where(item => item.CategoryId == categoryId)
            .Select(item => item.Name)
            .SingleAsync();
        db.Categories.Add(new Category { CategoryId = Guid.NewGuid(), Name = name, IsActive = true });

        var exception = await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());

        output.WriteLine(exception.GetBaseException().Message);
        Assert.Contains(ExceptionRecorder.SqlErrorNumbersOf(exception), number => number is 2601 or 2627);
        Assert.False(InventoryLotIdentityViolation.IsMatch(exception));
    }

    // ---------------------------------------------------------------- TC-02

    [SqlServerFact]
    public async Task TC02_ConfirmingDifferentLotsOfTheSameProductConcurrentlyLosesNothing()
    {
        await using var host = await SqlServerTestHost.CreateAsync();
        var fixture = await CreateFixtureAsync(host);
        var receivingIds = await CreateDraftsSequentiallyAsync(
            host, fixture, ConcurrentRequests, 3m, index => $"LOT-DIFF-{index}");

        var responses = await Task.WhenAll(receivingIds.Select(
            id => host.ConfirmAsync(fixture.Manager.AccessToken, id)));

        Report(host, "TC-02 different lots", responses);
        AssertStatuses(host, responses, HttpStatusCode.OK);
        await AssertInventoryMatchesMovementsAsync(host, fixture.ProductId, ConcurrentRequests * 3m);
        Assert.Equal(
            ConcurrentRequests,
            await host.ReadAsync(db => db.Inventory.CountAsync(
                row => row.ProductId == fixture.ProductId)));
    }

    [SqlServerFact]
    public async Task TC02_ConfirmingTheSameLotConcurrentlyLosesNoQuantity()
    {
        await using var host = await SqlServerTestHost.CreateAsync();
        var fixture = await CreateFixtureAsync(host);
        var receivingIds = await CreateDraftsSequentiallyAsync(
            host, fixture, ConcurrentRequests, 3m, _ => "LOT-SAME");

        var responses = await Task.WhenAll(receivingIds.Select(
            id => host.ConfirmAsync(fixture.Manager.AccessToken, id)));

        Report(host, "TC-02 same lot", responses);
        AssertStatuses(host, responses, HttpStatusCode.OK);
        await AssertInventoryMatchesMovementsAsync(host, fixture.ProductId, ConcurrentRequests * 3m);
        var row = Assert.Single(await host.ReadAsync(db => db.Inventory
            .Where(item => item.ProductId == fixture.ProductId)
            .ToListAsync()));
        Assert.Equal(ConcurrentRequests * 3m, row.QuantityOnHand);
    }

    // ---------------------------------------------------------------- TC-03

    [SqlServerFact]
    public async Task TC03_ConcurrentConfirmOfOneReceivingAppliesStockOnce()
    {
        await using var host = await SqlServerTestHost.CreateAsync();
        var fixture = await CreateFixtureAsync(host);
        var receivingId = (await CreateDraftsSequentiallyAsync(
            host, fixture, 1, 5m, _ => "LOT-ONCE")).Single();

        var responses = await Task.WhenAll(Enumerable.Range(0, ConcurrentRequests).Select(
            _ => host.ConfirmAsync(fixture.Manager.AccessToken, receivingId)));

        Report(host, "TC-03", responses);
        AssertNoUnexpectedServerErrors(host, responses);
        Assert.Single(responses, response => response.StatusCode == HttpStatusCode.OK);
        Assert.All(
            responses.Where(response => response.StatusCode != HttpStatusCode.OK),
            response => Assert.Equal(HttpStatusCode.Conflict, response.StatusCode));
        await AssertInventoryMatchesMovementsAsync(host, fixture.ProductId, 5m);
        Assert.Equal(
            1,
            await host.ReadAsync(db => db.StockMovements.CountAsync(
                movement => movement.ReceivingId == receivingId)));
        var statuses = await ReadStatusesAsync(host, receivingId);
        Assert.Equal((ReceivingStatuses.Confirmed, PurchaseStatuses.Received), statuses);
    }

    // ---------------------------------------------------------------- TC-04

    [SqlServerFact]
    public async Task TC04_CategoryChangedWhileConfirmWaitsForTheCategoryLockReturnsConflict()
    {
        await using var host = await SqlServerTestHost.CreateAsync();
        var fixture = await CreateFixtureAsync(host);
        var receivingId = (await CreateDraftsSequentiallyAsync(
            host, fixture, 1, 5m, _ => "LOT-NO-EXPIRY", expiryDate: null)).Single();
        var expiryCategoryId = await host.CreateCategoryAsync(requiresExpiryDate: true);

        var response = await RunWhileCategoryIsLockedAsync(
            host,
            fixture.CategoryId,
            () => host.ConfirmAsync(fixture.Manager.AccessToken, receivingId),
            (connection, transaction) => ExecuteAsync(
                connection,
                transaction,
                "UPDATE [Products] SET [CategoryId] = @category WHERE [ProductId] = @product",
                ("@category", expiryCategoryId),
                ("@product", fixture.ProductId)));

        Report(host, "TC-04 confirm", [response]);
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal(0, await host.ReadAsync(db => db.Inventory.CountAsync(
            row => row.ProductId == fixture.ProductId)));
        Assert.Equal(0, await host.ReadAsync(db => db.StockMovements.CountAsync(
            movement => movement.ReceivingId == receivingId)));
        Assert.Equal(
            (ReceivingStatuses.Draft, PurchaseStatuses.Draft),
            await ReadStatusesAsync(host, receivingId));
    }

    [SqlServerFact]
    public async Task TC04_CategoryChangedWhileCreateWaitsForTheCategoryLockReturnsConflict()
    {
        await using var host = await SqlServerTestHost.CreateAsync();
        var fixture = await CreateFixtureAsync(host);
        var (purchaseId, purchaseLineId) = (await CreatePurchasesAsync(host, fixture, 1, 5m)).Single();
        var expiryCategoryId = await host.CreateCategoryAsync(requiresExpiryDate: true);

        var response = await RunWhileCategoryIsLockedAsync(
            host,
            fixture.CategoryId,
            () => host.CreateDraftAsync(
                fixture.Manager.AccessToken, purchaseId, purchaseLineId, 5m, "LOT-CREATE", null),
            (connection, transaction) => ExecuteAsync(
                connection,
                transaction,
                "UPDATE [Products] SET [CategoryId] = @category WHERE [ProductId] = @product",
                ("@category", expiryCategoryId),
                ("@product", fixture.ProductId)));

        Report(host, "TC-04 create", [response]);
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal(0, await host.ReadAsync(db => db.Receivings.CountAsync(
            receiving => receiving.PurchaseId == purchaseId)));
        Assert.Equal(0, await host.ReadAsync(db => db.InventoryLots.CountAsync(
            lot => lot.ProductId == fixture.ProductId)));
    }

    // ---------------------------------------------------------------- TC-05

    [SqlServerFact]
    public async Task TC05_StaleInventoryVersionCannotOverwriteANewerUpdate()
    {
        await using var host = await SqlServerTestHost.CreateAsync();
        var fixture = await CreateFixtureAsync(host);
        var receivingId = (await CreateDraftsSequentiallyAsync(
            host, fixture, 1, 5m, _ => "LOT-VERSION")).Single();
        using (var confirmed = await host.ConfirmAsync(fixture.Manager.AccessToken, receivingId))
        {
            Assert.Equal(HttpStatusCode.OK, confirmed.StatusCode);
        }

        var before = await host.ReadAsync(db => db.Inventory
            .AsNoTracking()
            .SingleAsync(row => row.ProductId == fixture.ProductId));

        // The direct Inventory writes below bypass the service and have no StockMovement,
        // so they run in one transaction that is always rolled back. Both contexts share
        // the connection and transaction: the stale UPDATE matches no row because of its
        // Version predicate, which is exactly what the concurrency token guarantees.
        await using (var connection = new SqlConnection(host.ConnectionString))
        {
            await connection.OpenAsync();
            await using var transaction = await connection.BeginTransactionAsync();
            try
            {
                var options = new DbContextOptionsBuilder<AppDbContext>()
                    .UseSqlServer(connection)
                    .Options;
                await using var first = new AppDbContext(options);
                await using var second = new AppDbContext(options);
                await using var verify = new AppDbContext(options);
                await first.Database.UseTransactionAsync(transaction);
                await second.Database.UseTransactionAsync(transaction);
                await verify.Database.UseTransactionAsync(transaction);

                var firstRow = await first.Inventory.SingleAsync(row => row.ProductId == fixture.ProductId);
                var secondRow = await second.Inventory.SingleAsync(row => row.ProductId == fixture.ProductId);
                Assert.Equal(before.Version, firstRow.Version);
                Assert.Equal(before.Version, secondRow.Version);

                firstRow.QuantityOnHand += 1m;
                firstRow.Version = Guid.NewGuid();
                await first.SaveChangesAsync();
                secondRow.QuantityOnHand += 2m;
                secondRow.Version = Guid.NewGuid();

                await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() => second.SaveChangesAsync());
                var stored = await verify.Inventory
                    .AsNoTracking()
                    .SingleAsync(row => row.ProductId == fixture.ProductId);
                Assert.Equal(before.QuantityOnHand + 1m, stored.QuantityOnHand);
                Assert.Equal(firstRow.Version, stored.Version);
                Assert.NotEqual(before.Version, stored.Version);
            }
            finally
            {
                await transaction.RollbackAsync();
            }
        }

        // Nothing written by this test survives; Inventory still matches its movement.
        var after = await host.ReadAsync(db => db.Inventory
            .AsNoTracking()
            .SingleAsync(row => row.ProductId == fixture.ProductId));
        Assert.Equal(before.QuantityOnHand, after.QuantityOnHand);
        Assert.Equal(before.Version, after.Version);
        await AssertInventoryMatchesMovementsAsync(host, fixture.ProductId, 5m);
    }

    // ---------------------------------------------------------------- TC-06

    [SqlServerFact]
    public async Task TC06_FailureInsideConfirmRollsBackEveryWrite()
    {
        await using var host = await SqlServerTestHost.CreateAsync(maxBatchSize: 1);
        var targets = new[]
        {
            "INSERT INTO [Inventory]",
            "INSERT INTO [StockMovements]",
            "UPDATE [Receivings]",
            "UPDATE [PurchaseOrders]"
        };
        var anyPartialWrite = false;

        foreach (var target in targets)
        {
            var fixture = await CreateFixtureAsync(host);
            var receivingId = (await CreateDraftsSequentiallyAsync(
                host, fixture, 1, 5m, _ => "LOT-ROLLBACK")).Single();

            host.CommandFailures.FailOn(target);
            using var failed = await host.ConfirmAsync(fixture.Manager.AccessToken, receivingId);
            host.CommandFailures.Disable();
            var executed = host.CommandFailures.ExecutedWritesBeforeFailure;
            output.WriteLine($"{target}: {executed.Count} write(s) ran before the failure");
            anyPartialWrite |= executed.Count > 0;

            Assert.Equal(HttpStatusCode.InternalServerError, failed.StatusCode);
            Assert.Equal(0, await host.ReadAsync(db => db.Inventory.CountAsync(
                row => row.ProductId == fixture.ProductId)));
            Assert.Equal(0, await host.ReadAsync(db => db.StockMovements.CountAsync(
                movement => movement.ReceivingId == receivingId)));
            Assert.Equal(
                (ReceivingStatuses.Draft, PurchaseStatuses.Draft),
                await ReadStatusesAsync(host, receivingId));

            using var retry = await host.ConfirmAsync(fixture.Manager.AccessToken, receivingId);
            Assert.Equal(HttpStatusCode.OK, retry.StatusCode);
            await AssertInventoryMatchesMovementsAsync(host, fixture.ProductId, 5m);
        }

        Assert.True(anyPartialWrite, "No target failed after an earlier write; rollback was not exercised.");
    }

    // ---------------------------------------------------------------- TC-07

    /// <summary>
    /// Deadlock probe. It does not require deadlocks to be absent; it requires that every
    /// server error is a recorded SQL error 1205 and that data stays consistent.
    /// </summary>
    [SqlServerFact]
    public async Task TC07_ConcurrentCreatesAndConfirmsAcrossPurchasesStayConsistent()
    {
        await using var host = await SqlServerTestHost.CreateAsync();
        var fixture = await CreateFixtureAsync(host);
        var purchases = await CreatePurchasesAsync(host, fixture, ConcurrentRequests * 2, 2m);

        var creates = await Task.WhenAll(purchases.Select((purchase, index) =>
            host.CreateDraftAsync(
                fixture.Manager.AccessToken,
                purchase.PurchaseId,
                purchase.PurchaseLineId,
                2m,
                $"LOT-PROBE-{index % 3}",
                null)));
        Report(host, "TC-07 creates", creates);
        AssertOnlyDeadlockServerErrors(host, creates);

        var createdIds = new List<Guid>();
        foreach (var response in creates.Where(item => item.StatusCode == HttpStatusCode.Created))
        {
            using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
            createdIds.Add(json.RootElement.GetProperty("receivingId").GetGuid());
        }

        foreach (var (purchase, response) in purchases.Zip(creates))
        {
            if (response.StatusCode != HttpStatusCode.Created)
            {
                Assert.Equal(0, await host.ReadAsync(db => db.Receivings.CountAsync(
                    receiving => receiving.PurchaseId == purchase.PurchaseId)));
            }
        }

        var confirms = await Task.WhenAll(createdIds.Select(
            id => host.ConfirmAsync(fixture.Manager.AccessToken, id)));
        Report(host, "TC-07 confirms", confirms);
        AssertOnlyDeadlockServerErrors(host, confirms);

        var confirmedCount = confirms.Count(response => response.StatusCode == HttpStatusCode.OK);
        foreach (var (id, response) in createdIds.Zip(confirms))
        {
            var expected = response.StatusCode == HttpStatusCode.OK
                ? (ReceivingStatuses.Confirmed, PurchaseStatuses.Received)
                : (ReceivingStatuses.Draft, PurchaseStatuses.Draft);
            Assert.Equal(expected, await ReadStatusesAsync(host, id));
        }

        await AssertInventoryMatchesMovementsAsync(host, fixture.ProductId, confirmedCount * 2m);
        output.WriteLine(
            $"creates: {creates.Count(r => r.StatusCode == HttpStatusCode.Created)}/{creates.Length} created; "
            + $"confirms: {confirmedCount}/{confirms.Length} confirmed; "
            + $"SQL errors: [{string.Join(",", host.Exceptions.SqlErrorNumbers())}]");
    }

    /// <summary>
    /// Deadlock probe for a Product category move racing a Receiving confirm.
    /// ProductService locks only the target Category, Receiving locks the current one.
    /// </summary>
    [SqlServerFact]
    public async Task TC07_ProductMoveRacingConfirmStaysConsistent()
    {
        await using var host = await SqlServerTestHost.CreateAsync();
        var fixture = await CreateFixtureAsync(host);
        var catalogManager = await host.AddUserAsync(RoleAuthorizationPolicies.ManagerRole);
        var receivingId = (await CreateDraftsSequentiallyAsync(
            host, fixture, 1, 5m, _ => "LOT-MOVE")).Single();
        var targetCategoryId = await host.CreateCategoryAsync();
        var sku = await host.ReadAsync(db => db.Products
            .Where(item => item.ProductId == fixture.ProductId)
            .Select(item => item.Sku)
            .SingleAsync());

        var confirm = host.ConfirmAsync(fixture.Manager.AccessToken, receivingId);
        var move = host.SendAsync(
            HttpMethod.Put,
            $"/api/v1/products/{fixture.ProductId}",
            catalogManager.AccessToken,
            new
            {
                sku,
                name = "SQL Server test product",
                unitName = "piece",
                categoryId = targetCategoryId,
                sellingPrice = 10m
            });
        var responses = await Task.WhenAll(confirm, move);

        Report(host, "TC-07 product move (confirm, move)", responses);
        AssertOnlyDeadlockServerErrors(host, responses);
        var confirmed = responses[0].StatusCode == HttpStatusCode.OK;
        Assert.Equal(
            confirmed
                ? (ReceivingStatuses.Confirmed, PurchaseStatuses.Received)
                : (ReceivingStatuses.Draft, PurchaseStatuses.Draft),
            await ReadStatusesAsync(host, receivingId));
        await AssertInventoryMatchesMovementsAsync(host, fixture.ProductId, confirmed ? 5m : 0m);
    }

    // ---------------------------------------------------------------- TC-08

    public enum ProductScenario
    {
        SameProduct,
        SameCategoryDifferentProducts,
        DifferentCategories
    }

    /// <summary>
    /// Task 2C-06E: Create and Confirm at the same time after moving the Category lock
    /// before child reads and reading children with READCOMMITTEDLOCK. Expects no 1205 and
    /// no other server error. Not run until approved on BaoMart_IntegrationTest.
    /// </summary>
    [SqlServerTheory]
    [InlineData(ProductScenario.SameProduct)]
    [InlineData(ProductScenario.SameCategoryDifferentProducts)]
    [InlineData(ProductScenario.DifferentCategories)]
    public async Task TC08_ConcurrentCreateAndConfirmDoNotDeadlock(ProductScenario scenario)
    {
        await using var host = await SqlServerTestHost.CreateAsync();
        var fixture = await CreateFixtureAsync(host);
        var secondProductId = scenario switch
        {
            ProductScenario.SameProduct => fixture.ProductId,
            ProductScenario.SameCategoryDifferentProducts => await host.CreateProductAsync(fixture.CategoryId),
            _ => await host.CreateProductAsync(await host.CreateCategoryAsync())
        };
        var productIds = new[] { fixture.ProductId, secondProductId };

        var toConfirm = new List<Guid>();
        var toCreate = new List<(Guid PurchaseId, Guid PurchaseLineId)>();
        for (var i = 0; i < ConcurrentRequests; i++)
        {
            var productId = productIds[i % 2];
            var confirmPurchase = await host.CreatePurchaseAsync(
                fixture.Manager.AccessToken, fixture.SupplierId, productId, 2m);
            toConfirm.Add(await host.CreateDraftAndGetIdAsync(
                fixture.Manager.AccessToken,
                confirmPurchase.PurchaseId,
                confirmPurchase.PurchaseLineId,
                2m,
                "LOT-TC08",
                FutureDate()));
            toCreate.Add(await host.CreatePurchaseAsync(
                fixture.Manager.AccessToken, fixture.SupplierId, productId, 2m));
        }

        var confirms = toConfirm.Select(id => host.ConfirmAsync(fixture.Manager.AccessToken, id));
        var creates = toCreate.Select(purchase => host.CreateDraftAsync(
            fixture.Manager.AccessToken,
            purchase.PurchaseId,
            purchase.PurchaseLineId,
            2m,
            "LOT-TC08",
            FutureDate()));
        var responses = await Task.WhenAll(confirms.Concat(creates));

        Report(host, $"TC-08 {scenario}", responses);
        Assert.DoesNotContain(1205, host.Exceptions.SqlErrorNumbers());
        AssertStatuses(host, responses.Take(ConcurrentRequests), HttpStatusCode.OK);
        AssertStatuses(host, responses.Skip(ConcurrentRequests), HttpStatusCode.Created);
        foreach (var id in toConfirm)
        {
            Assert.Equal(
                (ReceivingStatuses.Confirmed, PurchaseStatuses.Received),
                await ReadStatusesAsync(host, id));
            Assert.Equal(1, await host.ReadAsync(db => db.StockMovements.CountAsync(
                movement => movement.ReceivingId == id)));
        }

        foreach (var productId in productIds.Distinct())
        {
            var confirmedForProduct = Enumerable.Range(0, ConcurrentRequests)
                .Count(index => productIds[index % 2] == productId);
            await AssertInventoryMatchesMovementsAsync(host, productId, confirmedForProduct * 2m);
        }
    }

    // ---------------------------------------------------------------- helpers

    private sealed record Fixture(
        Guid CategoryId,
        Guid SupplierId,
        Guid ProductId,
        TestUser Manager);

    private static async Task<Fixture> CreateFixtureAsync(SqlServerTestHost host)
    {
        var categoryId = await host.CreateCategoryAsync();
        var supplierId = await host.CreateSupplierAsync();
        var productId = await host.CreateProductAsync(categoryId);
        var manager = await host.AddUserAsync(RoleAuthorizationPolicies.ManagerRole);
        return new Fixture(categoryId, supplierId, productId, manager);
    }

    private static async Task<List<(Guid PurchaseId, Guid PurchaseLineId)>> CreatePurchasesAsync(
        SqlServerTestHost host,
        Fixture fixture,
        int count,
        decimal quantity)
    {
        var purchases = new List<(Guid, Guid)>();
        for (var i = 0; i < count; i++)
        {
            purchases.Add(await host.CreatePurchaseAsync(
                fixture.Manager.AccessToken, fixture.SupplierId, fixture.ProductId, quantity));
        }

        return purchases;
    }

    private static async Task<List<Guid>> CreateDraftsSequentiallyAsync(
        SqlServerTestHost host,
        Fixture fixture,
        int count,
        decimal quantity,
        Func<int, string> lotCode,
        DateOnly? expiryDate = null)
    {
        var ids = new List<Guid>();
        foreach (var (index, purchase) in (await CreatePurchasesAsync(host, fixture, count, quantity)).Index())
        {
            ids.Add(await host.CreateDraftAndGetIdAsync(
                fixture.Manager.AccessToken,
                purchase.PurchaseId,
                purchase.PurchaseLineId,
                quantity,
                lotCode(index),
                expiryDate));
        }

        return ids;
    }

    /// <summary>
    /// Holds UPDLOCK on a Category in a separate session, starts the request, waits until
    /// SQL Server reports that request as blocked by this session, runs the competing
    /// change, and commits. Needs VIEW SERVER STATE to observe the blocked request.
    /// </summary>
    private static async Task<HttpResponseMessage> RunWhileCategoryIsLockedAsync(
        SqlServerTestHost host,
        Guid categoryId,
        Func<Task<HttpResponseMessage>> request,
        Func<SqlConnection, SqlTransaction, Task> competingChange)
    {
        await using var connection = new SqlConnection(host.ConnectionString);
        await connection.OpenAsync();
        await using var transaction = (SqlTransaction)await connection.BeginTransactionAsync(
            IsolationLevel.ReadCommitted);
        await ExecuteAsync(
            connection,
            transaction,
            "SELECT [CategoryId] FROM [Categories] WITH (UPDLOCK, HOLDLOCK) WHERE [CategoryId] = @category",
            ("@category", categoryId));

        var pending = request();
        var deadline = DateTime.UtcNow.AddSeconds(15);
        while (true)
        {
            await using var probe = new SqlCommand(
                "SELECT COUNT(*) FROM sys.dm_exec_requests WHERE blocking_session_id = @@SPID",
                connection,
                transaction);
            if ((int)(await probe.ExecuteScalarAsync())! > 0)
            {
                break;
            }

            if (pending.IsCompleted || DateTime.UtcNow > deadline)
            {
                await transaction.RollbackAsync();
                var early = await pending;
                throw new InvalidOperationException(
                    $"The request was never observed waiting on the Category lock "
                    + $"(status {(int)early.StatusCode}). VIEW SERVER STATE is required.");
            }

            await Task.Delay(50);
        }

        await competingChange(connection, transaction);
        await transaction.CommitAsync();
        return await pending;
    }

    private static async Task ExecuteAsync(
        SqlConnection connection,
        SqlTransaction transaction,
        string sql,
        params (string Name, object Value)[] parameters)
    {
        await using var command = new SqlCommand(sql, connection, transaction);
        foreach (var (name, value) in parameters)
        {
            command.Parameters.AddWithValue(name, value);
        }

        await command.ExecuteNonQueryAsync();
    }

    private static async Task<(string Receiving, string Purchase)> ReadStatusesAsync(
        SqlServerTestHost host,
        Guid receivingId)
    {
        return await host.ReadAsync(async db =>
        {
            var row = await db.Receivings
                .Where(item => item.ReceivingId == receivingId)
                .Select(item => new { item.Status, PurchaseStatus = item.PurchaseOrder.Status })
                .SingleAsync();
            return (row.Status, row.PurchaseStatus);
        });
    }

    /// <summary>Lot rows sum to the product total, which equals the movements' total.</summary>
    private static async Task AssertInventoryMatchesMovementsAsync(
        SqlServerTestHost host,
        Guid productId,
        decimal expectedTotal)
    {
        var state = await host.ReadAsync(async db => new
        {
            Rows = await db.Inventory.Where(row => row.ProductId == productId).ToListAsync(),
            Movements = await db.StockMovements.Where(item => item.ProductId == productId).ToListAsync()
        });
        Assert.Equal(expectedTotal, state.Rows.Sum(row => row.QuantityOnHand));
        Assert.Equal(expectedTotal, state.Movements.Sum(item => item.QuantityChange));
        Assert.All(state.Rows, row => Assert.NotNull(row.LotId));
        Assert.All(state.Rows, row => Assert.True(row.QuantityOnHand >= 0m));
        foreach (var row in state.Rows)
        {
            Assert.Equal(
                row.QuantityOnHand,
                state.Movements.Where(item => item.LotId == row.LotId).Sum(item => item.QuantityChange));
        }
    }

    private void Report(SqlServerTestHost host, string label, IEnumerable<HttpResponseMessage> responses)
    {
        output.WriteLine($"{label}: [{string.Join(", ", responses.Select(r => (int)r.StatusCode))}]");
        if (host.Exceptions.All.Count > 0)
        {
            output.WriteLine(host.Exceptions.Describe());
        }
    }

    private static void AssertStatuses(
        SqlServerTestHost host,
        IEnumerable<HttpResponseMessage> responses,
        HttpStatusCode expected)
    {
        var actual = responses.Select(response => response.StatusCode).ToArray();
        Assert.True(
            actual.All(status => status == expected),
            $"Expected all {(int)expected}, got [{string.Join(", ", actual.Select(s => (int)s))}]. "
            + $"Recorded failures:{Environment.NewLine}{host.Exceptions.Describe()}");
    }

    private static void AssertNoUnexpectedServerErrors(
        SqlServerTestHost host,
        IEnumerable<HttpResponseMessage> responses)
    {
        Assert.True(
            responses.All(response => (int)response.StatusCode < 500),
            $"Server errors were returned:{Environment.NewLine}{host.Exceptions.Describe()}");
    }

    /// <summary>A 500 is acceptable only if each one is a recorded SQL deadlock (1205).</summary>
    private static void AssertOnlyDeadlockServerErrors(
        SqlServerTestHost host,
        IEnumerable<HttpResponseMessage> responses)
    {
        var serverErrors = responses.Count(response => (int)response.StatusCode >= 500);
        var deadlocks = host.Exceptions.All.Count(exception =>
            ExceptionRecorder.SqlErrorNumbersOf(exception).Contains(1205));
        Assert.True(
            host.Exceptions.All.Count == deadlocks && serverErrors <= deadlocks,
            $"Server errors other than deadlocks:{Environment.NewLine}{host.Exceptions.Describe()}");
    }

    private static InventoryLot NewLot(Fixture fixture, string lotCode) => new()
    {
        LotId = Guid.NewGuid(),
        ProductId = fixture.ProductId,
        SupplierId = fixture.SupplierId,
        LotCode = lotCode,
        CreatedAt = DateTime.UtcNow
    };

    private static DateOnly FutureDate() => DateOnly.FromDateTime(DateTime.UtcNow.AddDays(30));
}

/// <summary>SQL Server tests share one database, so they do not run in parallel.</summary>
[CollectionDefinition(Name, DisableParallelization = true)]
public sealed class SqlServerCollection
{
    public const string Name = "SqlServer";
}
