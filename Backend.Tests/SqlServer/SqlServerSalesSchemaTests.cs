using Backend.Data;
using Backend.Models;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Xunit.Abstractions;
using Microsoft.EntityFrameworkCore.Storage;

namespace Backend.Tests.SqlServer;

/// <summary>
/// Task 4-A: migration 11 (AddSalesAndSaleStockMovements) schema and constraints on SQL
/// Server. Every constraint test runs inside one transaction that is always rolled back,
/// so these tests leave no rows behind. Skipped unless the SQL Server test database is
/// configured.
/// </summary>
[Collection(SqlServerCollection.Name)]
public sealed class SqlServerSalesSchemaTests(ITestOutputHelper output)
{
    private const int CheckViolation = 547;
    private const int UniqueIndexViolation = 2601;

    [SqlServerFact]
    public async Task M11_MigrationHistoryAndSalesSchemaArePresent()
    {
        await using var db = await OpenAsync();

        var history = await db.Database.SqlQueryRaw<string>(
                "SELECT [MigrationId] AS [Value] FROM [__EFMigrationsHistory] ORDER BY [MigrationId]")
            .ToListAsync();
        output.WriteLine($"Migration history ({history.Count}): {string.Join(", ", history)}");
        Assert.Equal(11, history.Count);
        Assert.Equal("20261201073833_AddSalesAndSaleStockMovements", history[^1]);
        Assert.Empty(await db.Database.GetPendingMigrationsAsync());

        var tables = await Strings(db,
            "SELECT [name] AS [Value] FROM sys.tables WHERE [name] IN "
            + "('SalesOrders','SalesOrderLines','SalesOrderLineLots','Payments') ORDER BY [name]");
        Assert.Equal(new[] { "Payments", "SalesOrderLineLots", "SalesOrderLines", "SalesOrders" }, tables);

        var movementColumns = await Strings(db,
            "SELECT c.[name] + ':' + t.[name] + ':' + CASE c.is_nullable WHEN 1 THEN 'NULL' ELSE 'NOT NULL' END AS [Value] "
            + "FROM sys.columns c JOIN sys.types t ON t.user_type_id = c.user_type_id "
            + "WHERE c.object_id = OBJECT_ID('dbo.StockMovements') AND c.[name] IN ('MovementType','ReceivingId','SalesOrderId') "
            + "ORDER BY c.[name]");
        Assert.Equal(
            new[] { "MovementType:nvarchar:NOT NULL", "ReceivingId:uniqueidentifier:NULL", "SalesOrderId:uniqueidentifier:NULL" },
            movementColumns);

        var checks = await Strings(db,
            "SELECT OBJECT_NAME(parent_object_id) + '.' + [name] AS [Value] FROM sys.check_constraints "
            + "WHERE OBJECT_NAME(parent_object_id) IN ('StockMovements','SalesOrders','SalesOrderLines','SalesOrderLineLots','Payments') "
            + "ORDER BY [Value]");
        output.WriteLine($"CHECK constraints: {string.Join(", ", checks)}");
        Assert.Equal(
            new[]
            {
                "Payments.CK_Payments_Amount_Positive",
                "Payments.CK_Payments_PaymentMethod",
                "SalesOrderLineLots.CK_SalesOrderLineLots_Quantity_Positive",
                "SalesOrderLines.CK_SalesOrderLines_LineTotal_NonNegative",
                "SalesOrderLines.CK_SalesOrderLines_Quantity_Positive",
                "SalesOrderLines.CK_SalesOrderLines_UnitPrice_NonNegative",
                "SalesOrders.CK_SalesOrders_Status",
                "SalesOrders.CK_SalesOrders_Subtotal_NonNegative",
                "SalesOrders.CK_SalesOrders_TotalAmount_EqualsSubtotal",
                "StockMovements.CK_StockMovements_MovementType_Source",
                "StockMovements.CK_StockMovements_QuantityChange_Positive"
            },
            checks);

        var indexes = await Strings(db,
            "SELECT OBJECT_NAME(i.object_id) + '.' + i.[name] + '|' + CASE i.is_unique WHEN 1 THEN 'U' ELSE 'N' END "
            + "+ '|' + ISNULL(i.filter_definition, '') AS [Value] FROM sys.indexes i "
            + "WHERE OBJECT_NAME(i.object_id) IN ('StockMovements','SalesOrders','SalesOrderLines','SalesOrderLineLots','Payments') "
            + "AND i.[name] IS NOT NULL AND i.is_primary_key = 0 ORDER BY [Value]");
        foreach (var index in indexes)
        {
            output.WriteLine($"Index: {index}");
        }

        Assert.Contains("Payments.IX_Payments_SalesOrderId|U|", indexes);
        Assert.Contains("SalesOrders.IX_SalesOrders_OrderCode|U|", indexes);
        Assert.Contains("SalesOrderLines.IX_SalesOrderLines_SalesOrderId_ProductId|U|", indexes);
        Assert.Contains("SalesOrderLineLots.IX_SalesOrderLineLots_SalesOrderLineId_LotId|U|", indexes);
        Assert.Contains("StockMovements.IX_StockMovements_ReceivingId_LotId|U|([LotId] IS NOT NULL AND [ReceivingId] IS NOT NULL)", indexes);
        Assert.Contains("StockMovements.IX_StockMovements_ReceivingId_ProductId_Legacy|U|([LotId] IS NULL AND [ReceivingId] IS NOT NULL)", indexes);
        Assert.Contains("StockMovements.IX_StockMovements_SalesOrderId_LotId|U|([SalesOrderId] IS NOT NULL AND [LotId] IS NOT NULL)", indexes);
        Assert.Contains("StockMovements.IX_StockMovements_SalesOrderId|N|", indexes);
        Assert.Contains("StockMovements.IX_StockMovements_ReceivingId|N|", indexes);

        var orderCode = await Strings(db,
            "SELECT t.[name] + '(' + CAST(c.max_length / 2 AS nvarchar(10)) + ')' AS [Value] FROM sys.columns c "
            + "JOIN sys.types t ON t.user_type_id = c.user_type_id "
            + "WHERE c.object_id = OBJECT_ID('dbo.SalesOrders') AND c.[name] = 'OrderCode'");
        Assert.Equal(new[] { "nvarchar(40)" }, orderCode);

        var foreignKeys = await Strings(db,
            "SELECT [name] AS [Value] FROM sys.foreign_keys WHERE parent_object_id = OBJECT_ID('dbo.StockMovements') ORDER BY [name]");
        Assert.Contains("FK_StockMovements_Receivings_ReceivingId", foreignKeys);
        Assert.Contains("FK_StockMovements_SalesOrders_SalesOrderId", foreignKeys);

        var nonReceipt = await Ints(db,
            "SELECT COUNT(*) AS [Value] FROM dbo.StockMovements WHERE [MovementType] = N'RECEIPT' AND [ReceivingId] IS NULL");
        Assert.Equal(new[] { 0 }, nonReceipt);
    }

    [SqlServerFact]
    public Task A01_A02_A03_SalesOrderAndCashAndQrPaymentsInsert() => InRolledBackTransactionAsync(async (db, seed) =>
    {
        var cashOrder = await InsertOrderAsync(db, seed, 25m);
        var qrOrder = await InsertOrderAsync(db, seed, 40m);

        await InsertPaymentAsync(db, seed, cashOrder, PaymentMethods.Cash, 25m);
        await InsertPaymentAsync(db, seed, qrOrder, PaymentMethods.Qr, 40m);

        Assert.Equal(2, await db.SalesOrders.CountAsync(order => order.SalesOrderId == cashOrder || order.SalesOrderId == qrOrder));
        Assert.Equal(
            new[] { "CASH", "QR" },
            await db.Payments
                .Where(payment => payment.SalesOrderId == cashOrder || payment.SalesOrderId == qrOrder)
                .OrderBy(payment => payment.PaymentMethod)
                .Select(payment => payment.PaymentMethod)
                .ToListAsync());
    });

    [SqlServerFact]
    public Task A04_A05_SaleAndReceiptMovementsInsertWithOneSource() => InRolledBackTransactionAsync(async (db, seed) =>
    {
        var order = await InsertOrderAsync(db, seed, 10m);

        await InsertMovementAsync(db, seed, StockMovementTypes.Sale, receivingId: null, salesOrderId: order, 1m);
        await InsertMovementAsync(db, seed, StockMovementTypes.Receipt, seed.ReceivingId, salesOrderId: null, 5m);

        var rows = await db.StockMovements
            .Where(movement => movement.ProductId == seed.ProductId)
            .OrderBy(movement => movement.MovementType)
            .Select(movement => new { movement.MovementType, movement.ReceivingId, movement.SalesOrderId })
            .ToListAsync();
        Assert.Equal(2, rows.Count);
        Assert.Equal(("RECEIPT", seed.ReceivingId, (Guid?)null), (rows[0].MovementType, rows[0].ReceivingId, rows[0].SalesOrderId));
        Assert.Equal(("SALE", (Guid?)null, order), (rows[1].MovementType, rows[1].ReceivingId, rows[1].SalesOrderId!.Value));
    });

    [SqlServerFact]
    public Task A06_A07_A08_InvalidSourceCombinationsAndTypesAreRejected() => InRolledBackTransactionAsync(async (db, seed) =>
    {
        var order = await InsertOrderAsync(db, seed, 10m);
        (string Type, Guid? ReceivingId, Guid? SalesOrderId, string Label)[] invalid =
        [
            (StockMovementTypes.Receipt, seed.ReceivingId, order, "RECEIPT with both sources"),
            (StockMovementTypes.Sale, seed.ReceivingId, order, "SALE with both sources"),
            (StockMovementTypes.Receipt, null, order, "RECEIPT with only SalesOrderId"),
            (StockMovementTypes.Sale, seed.ReceivingId, null, "SALE with only ReceivingId"),
            (StockMovementTypes.Sale, null, null, "SALE with no source"),
            ("ADJUST", seed.ReceivingId, null, "unknown MovementType ADJUST"),
            ("", null, order, "empty MovementType")
        ];

        foreach (var (type, receivingId, salesOrderId, label) in invalid)
        {
            var exception = await Assert.ThrowsAsync<SqlException>(
                () => InsertMovementAsync(db, seed, type, receivingId, salesOrderId, 1m));
            output.WriteLine($"{label}: SQL {exception.Number}");
            Assert.Equal(CheckViolation, exception.Number);
            Assert.Contains("CK_StockMovements_MovementType_Source", exception.Message);
        }

        Assert.Equal(0, await db.StockMovements.CountAsync(movement => movement.ProductId == seed.ProductId));
    });

    /// <summary>
    /// Known finding (Task 4): the database default collation is case-insensitive, so the
    /// CHECK constraints compare 'SALE', 'CASH' and 'COMPLETED' case-insensitively and accept
    /// lower-case values. The application only writes the upper-case constants. This test
    /// records the actual behaviour; a binary-collation CHECK would need a new migration.
    /// </summary>
    [SqlServerFact]
    public Task A08b_KnownFinding_CheckConstraintsAreCaseInsensitive() => InRolledBackTransactionAsync(async (db, seed) =>
    {
        var collation = await Strings(db,
            "SELECT CAST(c.collation_name AS nvarchar(128)) AS [Value] FROM sys.columns c "
            + "WHERE c.object_id = OBJECT_ID('dbo.StockMovements') AND c.[name] = 'MovementType'");
        output.WriteLine($"StockMovements.MovementType collation: {collation.Single()}");

        var order = await InsertOrderAsync(db, seed, 10m);
        await InsertMovementAsync(db, seed, "sale", null, order, 1m);
        await InsertPaymentAsync(db, seed, order, "cash", 10m);
        await db.Database.ExecuteSqlInterpolatedAsync(
            $"INSERT INTO [SalesOrders] ([SalesOrderId], [OrderCode], [EmployeeId], [CreatedAt], [Subtotal], [TotalAmount], [Status]) VALUES ({Guid.NewGuid()}, {"BM-" + Guid.NewGuid().ToString("N")}, {seed.EmployeeId}, SYSUTCDATETIME(), 1, 1, N'completed')");
        output.WriteLine("FINDING: lower-case 'sale', 'cash' and 'completed' are accepted by the CHECK constraints.");
        Assert.Contains("_CI_", collation.Single());
    });

    [SqlServerFact]
    public Task A09_NonPositiveQuantityChangeIsRejected() => InRolledBackTransactionAsync(async (db, seed) =>
    {
        var order = await InsertOrderAsync(db, seed, 10m);
        foreach (var quantity in new[] { 0m, -1m })
        {
            var exception = await Assert.ThrowsAsync<SqlException>(
                () => InsertMovementAsync(db, seed, StockMovementTypes.Sale, null, order, quantity));
            output.WriteLine($"QuantityChange {quantity}: SQL {exception.Number}");
            Assert.Equal(CheckViolation, exception.Number);
            Assert.Contains("CK_StockMovements_QuantityChange_Positive", exception.Message);
        }
    });

    [SqlServerFact]
    public Task A10_FilteredUniqueIndexesSeparateReceiptAndSaleKeys() => InRolledBackTransactionAsync(async (db, seed) =>
    {
        var firstOrder = await InsertOrderAsync(db, seed, 10m);
        var secondOrder = await InsertOrderAsync(db, seed, 10m);

        // Allowed: several SALE rows (ReceivingId NULL) for the same lot in different orders,
        // and a RECEIPT for the same lot. Without the ReceivingId IS NOT NULL filter these
        // NULL ReceivingIds would collide in IX_StockMovements_ReceivingId_LotId.
        await InsertMovementAsync(db, seed, StockMovementTypes.Receipt, seed.ReceivingId, null, 5m);
        await InsertMovementAsync(db, seed, StockMovementTypes.Sale, null, firstOrder, 1m);
        await InsertMovementAsync(db, seed, StockMovementTypes.Sale, null, secondOrder, 1m);

        var receiptDuplicate = await Assert.ThrowsAsync<SqlException>(
            () => InsertMovementAsync(db, seed, StockMovementTypes.Receipt, seed.ReceivingId, null, 1m));
        output.WriteLine($"Duplicate RECEIPT (ReceivingId, LotId): SQL {receiptDuplicate.Number}");
        Assert.Equal(UniqueIndexViolation, receiptDuplicate.Number);
        Assert.Contains("IX_StockMovements_ReceivingId_LotId", receiptDuplicate.Message);

        var saleDuplicate = await Assert.ThrowsAsync<SqlException>(
            () => InsertMovementAsync(db, seed, StockMovementTypes.Sale, null, firstOrder, 1m));
        output.WriteLine($"Duplicate SALE (SalesOrderId, LotId): SQL {saleDuplicate.Number}");
        Assert.Equal(UniqueIndexViolation, saleDuplicate.Number);
        Assert.Contains("IX_StockMovements_SalesOrderId_LotId", saleDuplicate.Message);

        Assert.Equal(3, await db.StockMovements.CountAsync(movement => movement.ProductId == seed.ProductId));
    });

    [SqlServerFact]
    public Task A11_ASalesOrderCannotHaveTwoPayments() => InRolledBackTransactionAsync(async (db, seed) =>
    {
        var order = await InsertOrderAsync(db, seed, 10m);
        await InsertPaymentAsync(db, seed, order, PaymentMethods.Cash, 10m);

        var exception = await Assert.ThrowsAsync<SqlException>(
            () => InsertPaymentAsync(db, seed, order, PaymentMethods.Qr, 10m));
        output.WriteLine($"Second payment: SQL {exception.Number}");
        Assert.Equal(UniqueIndexViolation, exception.Number);
        Assert.Contains("IX_Payments_SalesOrderId", exception.Message);

        var otherOrder = await InsertOrderAsync(db, seed, 10m);
        var invalidMethod = await Assert.ThrowsAsync<SqlException>(
            () => InsertPaymentAsync(db, seed, otherOrder, "CREDIT", 10m));
        Assert.Equal(CheckViolation, invalidMethod.Number);
        Assert.Contains("CK_Payments_PaymentMethod", invalidMethod.Message);
    });

    private static async Task<AppDbContext> OpenAsync()
    {
        var connectionString = await SqlServerTestDatabase.GetConnectionStringAsync();
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlServer(connectionString)
            .Options;
        return new AppDbContext(options);
    }

    private static async Task<List<string>> Strings(AppDbContext db, string sql) =>
        await db.Database.SqlQueryRaw<string>(sql).ToListAsync();

    private static async Task<List<int>> Ints(AppDbContext db, string sql) =>
        await db.Database.SqlQueryRaw<int>(sql).ToListAsync();

    /// <summary>
    /// Seeds a user, category, supplier, product, lot, purchase and receiving inside a
    /// transaction, runs the test body, then rolls everything back.
    /// </summary>
    private static async Task InRolledBackTransactionAsync(Func<AppDbContext, Seed, Task> body)
    {
        await using var db = await OpenAsync();
        await using IDbContextTransaction transaction = await db.Database.BeginTransactionAsync();
        try
        {
            var role = await db.Roles.SingleAsync(item => item.RoleCode == "CASHIER");
            var now = DateTime.UtcNow;
            var employee = new Employee
            {
                EmployeeId = Guid.NewGuid(),
                FullName = "SqlTest schema employee",
                IsActive = true
            };
            var user = new User
            {
                UserId = Guid.NewGuid(),
                EmployeeId = employee.EmployeeId,
                RoleId = role.RoleId,
                Email = $"sqltest-schema-{Guid.NewGuid():N}@example.com",
                PasswordHash = "not-a-real-hash",
                IsActive = true
            };
            var category = new Category
            {
                CategoryId = Guid.NewGuid(),
                Name = $"SqlTest-Schema-Category-{Guid.NewGuid():N}",
                IsActive = true
            };
            var supplier = new Supplier
            {
                SupplierId = Guid.NewGuid(),
                Name = $"SqlTest-Schema-Supplier-{Guid.NewGuid():N}",
                IsActive = true
            };
            var product = new Product
            {
                ProductId = Guid.NewGuid(),
                CategoryId = category.CategoryId,
                Sku = $"SQLT-{Guid.NewGuid():N}",
                Name = "SqlTest schema product",
                SellingPrice = 10m,
                UnitName = "piece",
                IsActive = true
            };
            var lot = new InventoryLot
            {
                LotId = Guid.NewGuid(),
                ProductId = product.ProductId,
                SupplierId = supplier.SupplierId,
                LotCode = "SQLT-SCHEMA-LOT",
                CreatedAt = now
            };
            var purchase = new PurchaseOrder
            {
                PurchaseId = Guid.NewGuid(),
                SupplierId = supplier.SupplierId,
                SupplierNameSnapshot = supplier.Name,
                Status = PurchaseStatuses.Draft,
                TotalAmount = 0m,
                CreatedBy = user.UserId,
                CreatedAt = now
            };
            var receiving = new Receiving
            {
                ReceivingId = Guid.NewGuid(),
                PurchaseId = purchase.PurchaseId,
                Status = ReceivingStatuses.Draft,
                CreatedBy = user.UserId,
                CreatedAt = now
            };
            db.AddRange(employee, user, category, supplier, product, lot, purchase, receiving);
            await db.SaveChangesAsync();
            db.ChangeTracker.Clear();

            await body(db, new Seed(user.UserId, employee.EmployeeId, product.ProductId, lot.LotId, receiving.ReceivingId));
        }
        finally
        {
            await transaction.RollbackAsync();
        }
    }

    private static async Task<Guid> InsertOrderAsync(AppDbContext db, Seed seed, decimal total)
    {
        var orderId = Guid.NewGuid();
        var code = $"BM-{Guid.NewGuid():N}";
        await db.Database.ExecuteSqlInterpolatedAsync(
            $"INSERT INTO [SalesOrders] ([SalesOrderId], [OrderCode], [EmployeeId], [CreatedAt], [Subtotal], [TotalAmount], [Status]) VALUES ({orderId}, {code}, {seed.EmployeeId}, SYSUTCDATETIME(), {total}, {total}, N'COMPLETED')");
        return orderId;
    }

    private static Task InsertPaymentAsync(AppDbContext db, Seed seed, Guid orderId, string method, decimal amount)
    {
        return db.Database.ExecuteSqlInterpolatedAsync(
            $"INSERT INTO [Payments] ([PaymentId], [SalesOrderId], [PaymentMethod], [Amount], [PaidAt], [ConfirmedByEmployeeId]) VALUES ({Guid.NewGuid()}, {orderId}, {method}, {amount}, SYSUTCDATETIME(), {seed.EmployeeId})");
    }

    private static Task InsertMovementAsync(
        AppDbContext db,
        Seed seed,
        string movementType,
        Guid? receivingId,
        Guid? salesOrderId,
        decimal quantity)
    {
        return db.Database.ExecuteSqlInterpolatedAsync(
            $"INSERT INTO [StockMovements] ([StockMovementId], [ProductId], [MovementType], [ReceivingId], [SalesOrderId], [LotId], [QuantityChange], [CreatedBy], [CreatedAt]) VALUES ({Guid.NewGuid()}, {seed.ProductId}, {movementType}, {receivingId}, {salesOrderId}, {seed.LotId}, {quantity}, {seed.UserId}, SYSUTCDATETIME())");
    }

    private sealed record Seed(Guid UserId, Guid EmployeeId, Guid ProductId, Guid LotId, Guid ReceivingId);
}
