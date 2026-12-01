using Backend.Data;
using Backend.Models;
using Backend.Tests.Helpers;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace Backend.Tests.Data;

/// <summary>
/// Database-level behaviour of the Sales schema and the StockMovement source rule on an
/// in-memory SQLite database (same approach as the existing SQLite tests). This checks the
/// constraints and partial unique indexes the model declares; it does not test SQL Server.
/// </summary>
public sealed class SalesSchemaSqliteConstraintTests : IAsyncLifetime
{
    private SqliteConnection connection = null!;
    private DbContextOptions<AppDbContext> options = null!;
    private Seed seed = null!;

    static SalesSchemaSqliteConstraintTests()
    {
        SqliteTestProvider.Initialize();
    }

    public async Task InitializeAsync()
    {
        connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        SqliteTestProvider.RegisterEmailCollation(connection);
        options = new DbContextOptionsBuilder<AppDbContext>().UseSqlite(connection).Options;
        await using var db = new AppDbContext(options);
        await db.Database.EnsureCreatedAsync();
        seed = await SeedAsync(db);
    }

    public async Task DisposeAsync() => await connection.DisposeAsync();

    [Fact]
    public async Task SaleMovementRequiresSalesOrderAndNoReceiving()
    {
        var order = await AddOrderAsync("SO-1");

        await AddMovementAsync(StockMovementTypes.Sale, receivingId: null, salesOrderId: order);
        await AssertRejectedAsync(() => AddMovementAsync(StockMovementTypes.Sale, receivingId: null, salesOrderId: null));
        await AssertRejectedAsync(() => AddMovementAsync(StockMovementTypes.Sale, seed.ReceivingId, salesOrderId: order));
    }

    [Fact]
    public async Task ReceiptMovementRequiresReceivingAndNoSalesOrder()
    {
        var order = await AddOrderAsync("SO-2");

        await AddMovementAsync(StockMovementTypes.Receipt, seed.ReceivingId, salesOrderId: null);
        await AssertRejectedAsync(() => AddMovementAsync(StockMovementTypes.Receipt, receivingId: null, salesOrderId: null));
        await AssertRejectedAsync(() => AddMovementAsync(StockMovementTypes.Receipt, seed.ReceivingId, salesOrderId: order, lotId: seed.SecondLotId));
        await AssertRejectedAsync(() => AddMovementAsync("ADJUSTMENT", seed.ReceivingId, salesOrderId: null, lotId: seed.SecondLotId));
    }

    [Fact]
    public async Task SalesOfTheSameLotInDifferentOrdersDoNotCollideButRepeatsInOneOrderDo()
    {
        var first = await AddOrderAsync("SO-3");
        var second = await AddOrderAsync("SO-4");

        await AddMovementAsync(StockMovementTypes.Sale, receivingId: null, salesOrderId: first);
        await AddMovementAsync(StockMovementTypes.Sale, receivingId: null, salesOrderId: second);
        await AssertRejectedAsync(() => AddMovementAsync(StockMovementTypes.Sale, receivingId: null, salesOrderId: first));
    }

    [Fact]
    public async Task OrderCodeIsUniqueAndAnOrderHasAtMostOnePayment()
    {
        var order = await AddOrderAsync("SO-5");
        await AssertRejectedAsync(() => AddOrderAsync("SO-5"));

        await AddPaymentAsync(order, PaymentMethods.Cash);
        await AssertRejectedAsync(() => AddPaymentAsync(order, PaymentMethods.Qr));
        var other = await AddOrderAsync("SO-6");
        await AssertRejectedAsync(() => AddPaymentAsync(other, "CARD"));
    }

    [Fact]
    public async Task LinesAreUniquePerProductAndLotAllocationsUniquePerLot()
    {
        var order = await AddOrderAsync("SO-7");
        var line = await AddLineAsync(order);
        await AssertRejectedAsync(() => AddLineAsync(order));

        await AddAllocationAsync(line, seed.LotId, 1m);
        await AssertRejectedAsync(() => AddAllocationAsync(line, seed.LotId, 1m));
        await AssertRejectedAsync(() => AddAllocationAsync(line, seed.SecondLotId, 0m));
    }

    [Fact]
    public async Task OrderTotalsMustBeConsistentAndNonNegative()
    {
        await AssertRejectedAsync(() => AddOrderAsync("SO-8", subtotal: 10m, total: 9m));
        await AssertRejectedAsync(() => AddOrderAsync("SO-9", subtotal: -1m, total: -1m));
        await AssertRejectedAsync(() => AddOrderAsync("SO-10", status: "DRAFT"));
    }

    private async Task<Guid> AddOrderAsync(
        string code,
        decimal subtotal = 10m,
        decimal total = 10m,
        string status = SalesOrderStatuses.Completed)
    {
        await using var db = new AppDbContext(options);
        var order = new SalesOrder
        {
            SalesOrderId = Guid.NewGuid(),
            OrderCode = code,
            EmployeeId = seed.EmployeeId,
            CreatedAt = DateTime.UtcNow,
            Subtotal = subtotal,
            TotalAmount = total,
            Status = status
        };
        db.SalesOrders.Add(order);
        await db.SaveChangesAsync();
        return order.SalesOrderId;
    }

    private async Task<Guid> AddLineAsync(Guid orderId)
    {
        await using var db = new AppDbContext(options);
        var line = new SalesOrderLine
        {
            SalesOrderLineId = Guid.NewGuid(),
            SalesOrderId = orderId,
            ProductId = seed.ProductId,
            SkuSnapshot = "SKU-1",
            ProductNameSnapshot = "Product",
            UnitNameSnapshot = "piece",
            Quantity = 1m,
            UnitPrice = 10m,
            LineTotal = 10m
        };
        db.SalesOrderLines.Add(line);
        await db.SaveChangesAsync();
        return line.SalesOrderLineId;
    }

    private async Task AddAllocationAsync(Guid lineId, Guid lotId, decimal quantity)
    {
        await using var db = new AppDbContext(options);
        db.SalesOrderLineLots.Add(new SalesOrderLineLot
        {
            SalesOrderLineLotId = Guid.NewGuid(),
            SalesOrderLineId = lineId,
            LotId = lotId,
            Quantity = quantity
        });
        await db.SaveChangesAsync();
    }

    private async Task AddPaymentAsync(Guid orderId, string method)
    {
        await using var db = new AppDbContext(options);
        db.Payments.Add(new Payment
        {
            PaymentId = Guid.NewGuid(),
            SalesOrderId = orderId,
            PaymentMethod = method,
            Amount = 10m,
            PaidAt = DateTime.UtcNow,
            ConfirmedByEmployeeId = seed.EmployeeId
        });
        await db.SaveChangesAsync();
    }

    private async Task AddMovementAsync(string type, Guid? receivingId, Guid? salesOrderId, Guid? lotId = null)
    {
        await using var db = new AppDbContext(options);
        db.StockMovements.Add(new StockMovement
        {
            StockMovementId = Guid.NewGuid(),
            ProductId = seed.ProductId,
            MovementType = type,
            ReceivingId = receivingId,
            SalesOrderId = salesOrderId,
            LotId = lotId ?? seed.LotId,
            QuantityChange = 1m,
            CreatedBy = seed.UserId,
            CreatedAt = DateTime.UtcNow
        });
        await db.SaveChangesAsync();
    }

    private static async Task AssertRejectedAsync(Func<Task> action)
    {
        var exception = await Assert.ThrowsAsync<DbUpdateException>(action);
        Assert.IsType<SqliteException>(exception.InnerException);
    }

    private sealed record Seed(
        Guid EmployeeId,
        Guid UserId,
        Guid ProductId,
        Guid LotId,
        Guid SecondLotId,
        Guid ReceivingId);

    private static async Task<Seed> SeedAsync(AppDbContext db)
    {
        var role = new Role { RoleId = Guid.NewGuid(), RoleCode = "ADMIN", RoleName = "ADMIN", IsSystemRole = true, IsActive = true };
        var employee = new Employee { EmployeeId = Guid.NewGuid(), FullName = "Seller", IsActive = true };
        var user = new User { UserId = Guid.NewGuid(), EmployeeId = employee.EmployeeId, RoleId = role.RoleId, Email = "seller@example.com", PasswordHash = "x", IsActive = true };
        var category = new Category { CategoryId = Guid.NewGuid(), Name = "Category", IsActive = true };
        var supplier = new Supplier { SupplierId = Guid.NewGuid(), Name = "Supplier", IsActive = true };
        var product = new Product { ProductId = Guid.NewGuid(), CategoryId = category.CategoryId, Sku = "SKU-1", Name = "Product", SellingPrice = 10m, UnitName = "piece", IsActive = true };
        var lot = new InventoryLot { LotId = Guid.NewGuid(), ProductId = product.ProductId, SupplierId = supplier.SupplierId, LotCode = "LOT-1", CreatedAt = DateTime.UtcNow };
        var secondLot = new InventoryLot { LotId = Guid.NewGuid(), ProductId = product.ProductId, SupplierId = supplier.SupplierId, LotCode = "LOT-2", CreatedAt = DateTime.UtcNow };
        var purchase = new PurchaseOrder { PurchaseId = Guid.NewGuid(), SupplierId = supplier.SupplierId, SupplierNameSnapshot = "Supplier", Status = PurchaseStatuses.Received, CreatedBy = user.UserId, CreatedAt = DateTime.UtcNow };
        var receiving = new Receiving { ReceivingId = Guid.NewGuid(), PurchaseId = purchase.PurchaseId, Status = ReceivingStatuses.Confirmed, CreatedBy = user.UserId, CreatedAt = DateTime.UtcNow };
        db.AddRange(role, employee, user, category, supplier, product, lot, secondLot, purchase, receiving);
        await db.SaveChangesAsync();
        return new Seed(employee.EmployeeId, user.UserId, product.ProductId, lot.LotId, secondLot.LotId, receiving.ReceivingId);
    }
}
