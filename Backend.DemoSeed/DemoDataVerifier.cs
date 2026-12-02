using Backend.Authorization;
using Backend.Data;
using Backend.Models;
using Backend.Services;
using Microsoft.EntityFrameworkCore;

namespace Backend.DemoSeed;

public sealed record DemoCheck(string Code, string Name, bool Passed, string Detail);

/// <summary>
/// Invariants of docs/demo/DEMO_DATA.md section 11, checked on the stored data. Tables are
/// read into memory (the demo data is small), so the checks behave the same on SQL Server
/// and SQLite.
/// </summary>
public static class DemoDataVerifier
{
    public static async Task<IReadOnlyList<DemoCheck>> VerifyAsync(
        AppDbContext db,
        DateOnly today,
        CancellationToken cancellationToken = default)
    {
        var data = await DemoData.LoadAsync(db, cancellationToken);
        var checks = new List<DemoCheck>
        {
            CheckCounts(data),
            CheckOrderTotals(data),
            CheckAllocations(data),
            CheckPurchasing(data),
            CheckActors(data)
        };
        checks.AddRange(ReplayStock(data));
        checks.AddRange(CheckSituations(data, today));
        return checks;
    }

    // C01 counts --------------------------------------------------------------------------

    private static DemoCheck CheckCounts(DemoData d)
    {
        var expected = new (string Name, int Actual, int Min, int Max)[]
        {
            ("Users", d.Users.Count, 5, 5),
            ("Employees", d.Employees.Count, 6, 6),
            ("Categories", d.Categories.Count, 6, 6),
            ("Suppliers", d.Suppliers.Count, 5, 5),
            ("Suppliers inactive", d.Suppliers.Count(item => !item.IsActive), 1, 1),
            ("Products", d.Products.Count, 30, 30),
            ("Products inactive", d.Products.Count(item => !item.IsActive), 2, 2),
            ("PurchaseOrders", d.Purchases.Count, 10, 10),
            ("PurchaseOrders RECEIVED", d.Purchases.Count(item => item.Status == PurchaseStatuses.Received), 7, 7),
            ("PurchaseOrders DRAFT", d.Purchases.Count(item => item.Status == PurchaseStatuses.Draft), 2, 2),
            ("PurchaseOrders CANCELLED", d.Purchases.Count(item => item.Status == PurchaseStatuses.Cancelled), 1, 1),
            ("PurchaseOrderDetails", d.PurchaseLines.Count, 44, 44),
            ("Receivings CONFIRMED", d.Receivings.Count(item => item.Status == ReceivingStatuses.Confirmed), 7, 7),
            ("Receivings DRAFT", d.Receivings.Count(item => item.Status == ReceivingStatuses.Draft), 1, 1),
            ("Receivings", d.Receivings.Count, 8, 8),
            ("ReceivingDetails", d.ReceivingLines.Count, 40, 40),
            ("InventoryLots", d.Lots.Count, 40, 40),
            ("Inventory", d.Inventories.Count, 38, 38),
            ("StockMovements RECEIPT", d.Movements.Count(item => item.MovementType == StockMovementTypes.Receipt), 38, 38),
            ("SalesOrders", d.Orders.Count, 110, 130),
            ("Payments", d.Payments.Count, d.Orders.Count, d.Orders.Count),
            ("StockMovements SALE", d.Movements.Count(item => item.MovementType == StockMovementTypes.Sale), d.LineLots.Count, d.LineLots.Count)
        };
        var failures = expected.Where(item => item.Actual < item.Min || item.Actual > item.Max)
            .Select(item => $"{item.Name}={item.Actual} (expected {item.Min}..{item.Max})")
            .ToArray();
        return Result("C01", "Record counts", failures);
    }

    // C02 order totals and payments -------------------------------------------------------

    private static DemoCheck CheckOrderTotals(DemoData d)
    {
        var failures = new List<string>();
        var linesByOrder = d.OrderLines.ToLookup(line => line.SalesOrderId);
        var paymentsByOrder = d.Payments.ToLookup(payment => payment.SalesOrderId);
        foreach (var order in d.Orders)
        {
            var lines = linesByOrder[order.SalesOrderId].ToArray();
            var payments = paymentsByOrder[order.SalesOrderId].ToArray();
            if (lines.Length is < 1 or > 5)
            {
                failures.Add($"{order.OrderCode}: {lines.Length} lines");
            }

            if (lines.Any(line => line.LineTotal != SalesService.CalculateLineTotal(line.Quantity, line.UnitPrice)))
            {
                failures.Add($"{order.OrderCode}: line total");
            }

            if (order.Subtotal != lines.Sum(line => line.LineTotal) || order.TotalAmount != order.Subtotal)
            {
                failures.Add($"{order.OrderCode}: subtotal/total");
            }

            if (order.Status != SalesOrderStatuses.Completed)
            {
                failures.Add($"{order.OrderCode}: status {order.Status}");
            }

            if (payments.Length != 1
                || payments[0].Amount != order.TotalAmount
                || payments[0].PaidAt != order.CreatedAt
                || payments[0].ConfirmedByEmployeeId != order.EmployeeId
                || payments[0].PaymentMethod is not (PaymentMethods.Cash or PaymentMethods.Qr))
            {
                failures.Add($"{order.OrderCode}: payment");
            }
        }

        return Result("C02", "Order totals and one full payment per order", failures);
    }

    // C03 lot allocations -----------------------------------------------------------------

    private static DemoCheck CheckAllocations(DemoData d)
    {
        var failures = new List<string>();
        var allocationsByLine = d.LineLots.ToLookup(item => item.SalesOrderLineId);
        var lots = d.Lots.ToDictionary(lot => lot.LotId);
        foreach (var line in d.OrderLines)
        {
            var allocations = allocationsByLine[line.SalesOrderLineId].ToArray();
            if (allocations.Sum(item => item.Quantity) != line.Quantity)
            {
                failures.Add($"line {line.SkuSnapshot}: allocated {allocations.Sum(item => item.Quantity)} of {line.Quantity}");
            }

            if (allocations.Any(item => lots[item.LotId].ProductId != line.ProductId))
            {
                failures.Add($"line {line.SkuSnapshot}: lot of another product");
            }
        }

        return Result("C03", "Lot allocations sum to the line quantity", failures);
    }

    // C04-C06 replay of the stock ledger --------------------------------------------------

    private static IEnumerable<DemoCheck> ReplayStock(DemoData d)
    {
        var balance = new Dictionary<Guid, decimal>();
        var lots = d.Lots.ToDictionary(lot => lot.LotId);
        var requiresExpiry = d.Products.ToDictionary(
            product => product.ProductId,
            product => d.Categories.Single(category => category.CategoryId == product.CategoryId).RequiresExpiryDate);
        var linesByOrder = d.OrderLines.ToLookup(line => line.SalesOrderId);
        var allocationsByLine = d.LineLots.ToLookup(item => item.SalesOrderLineId);
        var negative = new List<string>();
        var unsellable = new List<string>();
        var fefo = new List<string>();

        var events = d.Movements.Where(item => item.MovementType == StockMovementTypes.Receipt)
            .Select(item => (At: item.CreatedAt, Kind: 0, Receipt: (StockMovement?)item, Order: (SalesOrder?)null))
            .Concat(d.Orders.Select(order => (At: order.CreatedAt, Kind: 1, Receipt: (StockMovement?)null, Order: (SalesOrder?)order)))
            .OrderBy(item => item.At)
            .ThenBy(item => item.Kind);

        foreach (var item in events)
        {
            if (item.Receipt is { } receipt)
            {
                balance[receipt.LotId!.Value] = balance.GetValueOrDefault(receipt.LotId.Value) + receipt.QuantityChange;
                continue;
            }

            var order = item.Order!;
            var storeDate = DemoTimeline.StoreDateOfUtc(order.CreatedAt);
            foreach (var line in linesByOrder[order.SalesOrderId])
            {
                var actual = allocationsByLine[line.SalesOrderLineId]
                    .GroupBy(allocation => allocation.LotId)
                    .ToDictionary(group => group.Key, group => group.Sum(allocation => allocation.Quantity));
                var stock = d.Lots.Where(lot => lot.ProductId == line.ProductId)
                    .Select(lot => new FefoLotStock(lot.LotId, lot.ExpiryDate, lot.CreatedAt, balance.GetValueOrDefault(lot.LotId)));
                var expected = FefoAllocator.Allocate(stock, line.Quantity, storeDate, requiresExpiry[line.ProductId]);
                if (expected is null
                    || expected.Count != actual.Count
                    || expected.Any(allocation => actual.GetValueOrDefault(allocation.LotId) != allocation.Quantity))
                {
                    fefo.Add($"{order.OrderCode} {line.SkuSnapshot}");
                }

                foreach (var (lotId, quantity) in actual)
                {
                    var lot = lots[lotId];
                    if (lot.ExpiryDate is DateOnly expiry && expiry < storeDate
                        || lot.ExpiryDate is null && requiresExpiry[line.ProductId]
                        || balance.GetValueOrDefault(lotId) <= 0m)
                    {
                        unsellable.Add($"{order.OrderCode} {line.SkuSnapshot}");
                    }

                    balance[lotId] = balance.GetValueOrDefault(lotId) - quantity;
                    if (balance[lotId] < 0m)
                    {
                        negative.Add($"{order.OrderCode} {line.SkuSnapshot}");
                    }
                }
            }
        }

        var mismatch = d.Lots
            .Where(lot => balance.GetValueOrDefault(lot.LotId)
                != d.Inventories.Where(inventory => inventory.LotId == lot.LotId).Sum(inventory => inventory.QuantityOnHand))
            .Select(lot => lot.LotCode)
            .ToList();
        var saleMovements = d.Movements.Where(item => item.MovementType == StockMovementTypes.Sale)
            .ToLookup(item => (item.SalesOrderId, item.LotId));
        foreach (var order in d.Orders)
        {
            foreach (var group in linesByOrder[order.SalesOrderId]
                         .SelectMany(line => allocationsByLine[line.SalesOrderLineId])
                         .GroupBy(allocation => allocation.LotId))
            {
                var movements = saleMovements[(order.SalesOrderId, group.Key)].ToArray();
                if (movements.Sum(movement => movement.QuantityChange) != group.Sum(allocation => allocation.Quantity)
                    || movements.Any(movement => movement.CreatedAt != order.CreatedAt || movement.ReceivingId is not null))
                {
                    mismatch.Add($"SALE movement {order.OrderCode}");
                }
            }
        }

        yield return Result("C04", "Inventory equals receipts minus sales and SALE movements match allocations", mismatch);
        yield return Result("C05", "Stock never negative; no sale from an expired or unreceived lot", negative.Concat(unsellable));
        yield return Result("C06", "FEFO allocation of every sale", fefo);
    }

    // C07 purchasing and receiving --------------------------------------------------------

    private static DemoCheck CheckPurchasing(DemoData d)
    {
        var failures = new List<string>();
        var purchaseLines = d.PurchaseLines.ToDictionary(line => line.PurchaseLineId);
        var purchases = d.Purchases.ToDictionary(purchase => purchase.PurchaseId);
        var receivings = d.Receivings.ToDictionary(receiving => receiving.ReceivingId);
        var lots = d.Lots.ToDictionary(lot => lot.LotId);
        var products = d.Products.ToDictionary(product => product.ProductId);
        var categories = d.Categories.ToDictionary(category => category.CategoryId);

        foreach (var purchase in d.Purchases)
        {
            var lines = d.PurchaseLines.Where(line => line.PurchaseId == purchase.PurchaseId).ToArray();
            if (purchase.TotalAmount != lines.Sum(line => line.LineTotal))
            {
                failures.Add($"purchase total {purchase.SupplierNameSnapshot}");
            }
        }

        foreach (var group in d.ReceivingLines.GroupBy(line => line.PurchaseLineId))
        {
            if (group.Sum(line => line.ReceivedQuantity) > purchaseLines[group.Key].OrderedQuantity)
            {
                failures.Add($"received more than ordered: {purchaseLines[group.Key].SkuSnapshot}");
            }
        }

        foreach (var line in d.ReceivingLines)
        {
            var purchaseLine = purchaseLines[line.PurchaseLineId];
            var purchase = purchases[purchaseLine.PurchaseId];
            var lot = line.LotId is Guid lotId ? lots.GetValueOrDefault(lotId) : null;
            if (lot is null || lot.ProductId != purchaseLine.ProductId || lot.SupplierId != purchase.SupplierId)
            {
                failures.Add($"lot of {purchaseLine.SkuSnapshot}");
                continue;
            }

            var requiresExpiry = categories[products[lot.ProductId].CategoryId].RequiresExpiryDate;
            if (requiresExpiry != lot.ExpiryDate.HasValue)
            {
                failures.Add($"expiry policy of lot {lot.LotCode}");
            }

            var receiving = receivings[line.ReceivingId];
            if (receiving.Status == ReceivingStatuses.Confirmed && purchase.Status != PurchaseStatuses.Received)
            {
                failures.Add($"purchase status of confirmed receiving {lot.LotCode}");
            }
        }

        return Result("C07", "Purchases and receivings are consistent", failures);
    }

    // C08 actors --------------------------------------------------------------------------

    private static DemoCheck CheckActors(DemoData d)
    {
        var failures = new List<string>();
        var roleOfUser = d.Users.ToDictionary(
            user => user.UserId,
            user => d.Roles.Single(role => role.RoleId == user.RoleId).RoleCode);
        var roleOfEmployee = d.Users.ToDictionary(user => user.EmployeeId, user => roleOfUser[user.UserId]);
        string Role(Guid userId) => roleOfUser.GetValueOrDefault(userId, "?");

        foreach (var purchase in d.Purchases.Where(purchase =>
                     Role(purchase.CreatedBy) is not (RoleAuthorizationPolicies.WarehouseStaffRole or RoleAuthorizationPolicies.ManagerRole)))
        {
            failures.Add($"purchase created by {Role(purchase.CreatedBy)}");
        }

        foreach (var receiving in d.Receivings)
        {
            if (Role(receiving.CreatedBy) is not (RoleAuthorizationPolicies.WarehouseStaffRole or RoleAuthorizationPolicies.ManagerRole))
            {
                failures.Add($"receiving created by {Role(receiving.CreatedBy)}");
            }

            if (receiving.Status == ReceivingStatuses.Confirmed
                && (receiving.ConfirmedBy is not Guid confirmedBy || Role(confirmedBy) != RoleAuthorizationPolicies.ManagerRole))
            {
                failures.Add("receiving confirmed by a non-MANAGER");
            }
        }

        foreach (var order in d.Orders.Where(order =>
                     roleOfEmployee.GetValueOrDefault(order.EmployeeId) is not (RoleAuthorizationPolicies.CashierRole or RoleAuthorizationPolicies.ManagerRole)))
        {
            failures.Add($"{order.OrderCode} sold by {roleOfEmployee.GetValueOrDefault(order.EmployeeId, "?")}");
        }

        return Result("C08", "Each step was done by a permitted role", failures);
    }

    // C09-C14 demo situations -------------------------------------------------------------

    private static IEnumerable<DemoCheck> CheckSituations(DemoData d, DateOnly today)
    {
        var onHand = d.Inventories.Where(item => item.LotId is not null)
            .GroupBy(item => item.LotId!.Value)
            .ToDictionary(group => group.Key, group => group.Sum(item => item.QuantityOnHand));
        Guid ProductId(string sku) => d.Products.Single(product => product.Sku == sku).ProductId;
        IEnumerable<InventoryLot> LotsOf(string sku) => d.Lots.Where(lot => lot.ProductId == ProductId(sku));
        decimal Stock(InventoryLot lot) => onHand.GetValueOrDefault(lot.LotId);

        var expired = LotsOf("DEMO-SU-001").Where(lot => lot.ExpiryDate < today && Stock(lot) > 0m).ToArray();
        yield return Check("C09", "Fresh milk: expired lot still in stock (10-20 units)",
            expired.Length == 1 && Stock(expired[0]) is >= 10m and <= 20m && expired[0].ExpiryDate == today.AddDays(-5),
            string.Join(", ", expired.Select(lot => $"{lot.LotCode} exp {lot.ExpiryDate} qty {Stock(lot)}")));

        foreach (var (code, sku, days) in new[] { ("C10", "DEMO-BK-004", 3), ("C11", "DEMO-SU-003", 6) })
        {
            var sellable = LotsOf(sku).Where(lot => lot.ExpiryDate >= today && Stock(lot) > 0m)
                .OrderBy(lot => lot.ExpiryDate)
                .ToArray();
            var first = sellable.FirstOrDefault();
            yield return Check(code, $"{sku}: earliest sellable lot expires on D+{days}",
                first is not null && first.ExpiryDate == today.AddDays(days),
                first is null ? "no sellable lot" : $"{first.LotCode} exp {first.ExpiryDate} qty {Stock(first)}");
        }

        var condensedMilk = ProductId("DEMO-SU-004");
        var condensedStock = d.Inventories.Where(item => item.ProductId == condensedMilk).Sum(item => item.QuantityOnHand);
        var reorder = d.Purchases.Where(purchase => purchase.Status == PurchaseStatuses.Draft)
            .Any(purchase => d.PurchaseLines.Any(line => line.PurchaseId == purchase.PurchaseId && line.ProductId == condensedMilk));
        yield return Check("C12", "Condensed milk sold out with a DRAFT reorder",
            condensedStock == 0m && reorder, $"stock {condensedStock}, draft reorder {reorder}");

        var noodles = ProductId("DEMO-GV-004");
        var shortLine = d.PurchaseLines.Where(line => line.ProductId == noodles && line.OrderedQuantity == 120m)
            .Select(line => d.ReceivingLines.Where(item => item.PurchaseLineId == line.PurchaseLineId).Sum(item => item.ReceivedQuantity))
            .Contains(80m);
        yield return Check("C13", "Instant noodles: one purchase received 80 of 120", shortLine, $"found {shortLine}");

        var draft = d.Receivings.Where(item => item.Status == ReceivingStatuses.Draft).ToArray();
        var draftLots = d.ReceivingLines.Where(line => draft.Any(item => item.ReceivingId == line.ReceivingId))
            .Select(line => line.LotId)
            .ToArray();
        var draftHasStock = draftLots.Any(lotId => lotId is Guid id
            && (onHand.ContainsKey(id) || d.Movements.Any(movement => movement.LotId == id)));
        yield return Check("C14", "Draft receiving: lots exist without stock or movements",
            draft.Length == 1 && draftLots.Length == 2 && !draftHasStock,
            $"draft receivings {draft.Length}, lots {draftLots.Length}, stock {draftHasStock}");
    }

    // helpers -----------------------------------------------------------------------------

    private static DemoCheck Result(string code, string name, IEnumerable<string> failures)
    {
        var list = failures.ToList();
        return new DemoCheck(code, name, list.Count == 0,
            list.Count == 0 ? "OK" : $"{list.Count} problem(s): {string.Join("; ", list.Take(5))}");
    }

    private static DemoCheck Check(string code, string name, bool passed, string detail) =>
        new(code, name, passed, detail);

    private sealed record DemoData(
        List<Role> Roles,
        List<User> Users,
        List<Employee> Employees,
        List<Category> Categories,
        List<Supplier> Suppliers,
        List<Product> Products,
        List<PurchaseOrder> Purchases,
        List<PurchaseOrderLine> PurchaseLines,
        List<Receiving> Receivings,
        List<ReceivingLine> ReceivingLines,
        List<InventoryLot> Lots,
        List<Inventory> Inventories,
        List<StockMovement> Movements,
        List<SalesOrder> Orders,
        List<SalesOrderLine> OrderLines,
        List<SalesOrderLineLot> LineLots,
        List<Payment> Payments)
    {
        public static async Task<DemoData> LoadAsync(AppDbContext db, CancellationToken ct) => new(
            await db.Roles.AsNoTracking().ToListAsync(ct),
            await db.Users.AsNoTracking().ToListAsync(ct),
            await db.Employees.AsNoTracking().ToListAsync(ct),
            await db.Categories.AsNoTracking().ToListAsync(ct),
            await db.Suppliers.AsNoTracking().ToListAsync(ct),
            await db.Products.AsNoTracking().ToListAsync(ct),
            await db.PurchaseOrders.AsNoTracking().ToListAsync(ct),
            await db.PurchaseOrderDetails.AsNoTracking().ToListAsync(ct),
            await db.Receivings.AsNoTracking().ToListAsync(ct),
            await db.ReceivingDetails.AsNoTracking().ToListAsync(ct),
            await db.InventoryLots.AsNoTracking().ToListAsync(ct),
            await db.Inventory.AsNoTracking().ToListAsync(ct),
            await db.StockMovements.AsNoTracking().ToListAsync(ct),
            await db.SalesOrders.AsNoTracking().ToListAsync(ct),
            await db.SalesOrderLines.AsNoTracking().ToListAsync(ct),
            await db.SalesOrderLineLots.AsNoTracking().ToListAsync(ct),
            await db.Payments.AsNoTracking().ToListAsync(ct));
    }
}
