using Backend.Data;
using Backend.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;

namespace Backend.Tests.Data;

/// <summary>
/// Sales schema (migration 11) model metadata. Uses the SQL Server provider only to build
/// the model; no connection is opened.
/// </summary>
public sealed class SalesSchemaModelTests
{
    [Fact]
    public void SalesTablesAndColumnsMatchTheApprovedDesign()
    {
        using var context = CreateContext();

        AssertColumns<SalesOrder>(context, "SalesOrders",
            ("SalesOrderId", "uniqueidentifier", false),
            ("OrderCode", "nvarchar(40)", false),
            ("EmployeeId", "uniqueidentifier", false),
            ("CreatedAt", "datetime2", false),
            ("Subtotal", "decimal(18,2)", false),
            ("TotalAmount", "decimal(18,2)", false),
            ("Status", "nvarchar(20)", false));
        AssertColumns<SalesOrderLine>(context, "SalesOrderLines",
            ("SalesOrderLineId", "uniqueidentifier", false),
            ("SalesOrderId", "uniqueidentifier", false),
            ("ProductId", "uniqueidentifier", false),
            ("SKUSnapshot", "nvarchar(50)", false),
            ("ProductNameSnapshot", "nvarchar(200)", false),
            ("UnitNameSnapshot", "nvarchar(50)", false),
            ("Quantity", "decimal(18,3)", false),
            ("UnitPrice", "decimal(18,2)", false),
            ("LineTotal", "decimal(18,2)", false));
        AssertColumns<SalesOrderLineLot>(context, "SalesOrderLineLots",
            ("SalesOrderLineLotId", "uniqueidentifier", false),
            ("SalesOrderLineId", "uniqueidentifier", false),
            ("LotId", "uniqueidentifier", false),
            ("Quantity", "decimal(18,3)", false));
        AssertColumns<Payment>(context, "Payments",
            ("PaymentId", "uniqueidentifier", false),
            ("SalesOrderId", "uniqueidentifier", false),
            ("PaymentMethod", "nvarchar(20)", false),
            ("Amount", "decimal(18,2)", false),
            ("PaidAt", "datetime2", false),
            ("ConfirmedByEmployeeId", "uniqueidentifier", false));
    }

    [Fact]
    public void OrderCodeHoldsUpToFortyCharactersAndFitsTheGuidBasedFormat()
    {
        using var context = CreateContext();
        var orderCode = context.Model.FindEntityType(typeof(SalesOrder))!
            .FindProperty(nameof(SalesOrder.OrderCode))!;
        Assert.Equal(40, orderCode.GetMaxLength());
        Assert.Equal("nvarchar(40)", orderCode.GetColumnType());
        // CheckoutService will generate codes as BM-{Guid.NewGuid():N} (35 characters).
        var sample = $"BM-{Guid.NewGuid():N}";
        Assert.Equal(35, sample.Length);
        Assert.True(sample.Length <= orderCode.GetMaxLength());
    }
    [Fact]
    public void SalesConstraintsAndUniqueIndexesAreDefined()
    {
        using var context = CreateContext();

        AssertChecks<SalesOrder>(context,
            ("CK_SalesOrders_Status", "[Status] IN ('COMPLETED')"),
            ("CK_SalesOrders_Subtotal_NonNegative", "[Subtotal] >= 0"),
            ("CK_SalesOrders_TotalAmount_EqualsSubtotal", "[TotalAmount] = [Subtotal]"));
        AssertChecks<SalesOrderLine>(context,
            ("CK_SalesOrderLines_Quantity_Positive", "[Quantity] > 0"),
            ("CK_SalesOrderLines_UnitPrice_NonNegative", "[UnitPrice] >= 0"),
            ("CK_SalesOrderLines_LineTotal_NonNegative", "[LineTotal] >= 0"));
        AssertChecks<SalesOrderLineLot>(context,
            ("CK_SalesOrderLineLots_Quantity_Positive", "[Quantity] > 0"));
        AssertChecks<Payment>(context,
            ("CK_Payments_PaymentMethod", "[PaymentMethod] IN ('CASH', 'QR')"),
            ("CK_Payments_Amount_Positive", "[Amount] > 0"));

        AssertIndex<SalesOrder>(context, "IX_SalesOrders_OrderCode", true, null, "OrderCode");
        AssertIndex<SalesOrderLine>(context, "IX_SalesOrderLines_SalesOrderId_ProductId", true, null, "SalesOrderId", "ProductId");
        AssertIndex<SalesOrderLineLot>(context, "IX_SalesOrderLineLots_SalesOrderLineId_LotId", true, null, "SalesOrderLineId", "LotId");
        AssertIndex<Payment>(context, "IX_Payments_SalesOrderId", true, null, "SalesOrderId");
    }

    [Fact]
    public void SalesForeignKeysUseNoActionAndTheExpectedPrincipals()
    {
        using var context = CreateContext();

        AssertForeignKey<SalesOrder>(context, "EmployeeId", typeof(Employee));
        AssertForeignKey<SalesOrderLine>(context, "SalesOrderId", typeof(SalesOrder));
        AssertForeignKey<SalesOrderLine>(context, "ProductId", typeof(Product));
        AssertForeignKey<SalesOrderLineLot>(context, "SalesOrderLineId", typeof(SalesOrderLine));
        AssertForeignKey<SalesOrderLineLot>(context, "LotId", typeof(InventoryLot));
        AssertForeignKey<Payment>(context, "SalesOrderId", typeof(SalesOrder));
        AssertForeignKey<Payment>(context, "ConfirmedByEmployeeId", typeof(Employee));
        AssertForeignKey<StockMovement>(context, "SalesOrderId", typeof(SalesOrder));
        AssertForeignKey<StockMovement>(context, "ReceivingId", typeof(Receiving));
    }

    [Fact]
    public void StockMovementSupportsReceiptAndSaleSources()
    {
        using var context = CreateContext();
        var entity = context.Model.FindEntityType(typeof(StockMovement))!;
        var table = StoreObjectIdentifier.Table("StockMovements");

        var movementType = entity.FindProperty(nameof(StockMovement.MovementType))!;
        Assert.False(movementType.IsNullable);
        Assert.Equal("nvarchar(20)", movementType.GetColumnType());
        Assert.True(entity.FindProperty(nameof(StockMovement.ReceivingId))!.IsColumnNullable(table));
        Assert.True(entity.FindProperty(nameof(StockMovement.SalesOrderId))!.IsColumnNullable(table));
        Assert.False(entity.FindProperty(nameof(StockMovement.QuantityChange))!.IsNullable);

        AssertChecks<StockMovement>(context,
            ("CK_StockMovements_QuantityChange_Positive", "[QuantityChange] > 0"),
            ("CK_StockMovements_MovementType_Source",
                "([MovementType] = 'RECEIPT' AND [ReceivingId] IS NOT NULL AND [SalesOrderId] IS NULL) "
                + "OR ([MovementType] = 'SALE' AND [ReceivingId] IS NULL AND [SalesOrderId] IS NOT NULL)"));

        AssertIndex<StockMovement>(context, "IX_StockMovements_ReceivingId_LotId", true,
            "[LotId] IS NOT NULL AND [ReceivingId] IS NOT NULL", "ReceivingId", "LotId");
        AssertIndex<StockMovement>(context, "IX_StockMovements_ReceivingId_ProductId_Legacy", true,
            "[LotId] IS NULL AND [ReceivingId] IS NOT NULL", "ReceivingId", "ProductId");
        AssertIndex<StockMovement>(context, "IX_StockMovements_SalesOrderId_LotId", true,
            "[SalesOrderId] IS NOT NULL AND [LotId] IS NOT NULL", "SalesOrderId", "LotId");
        AssertIndex<StockMovement>(context, "IX_StockMovements_SalesOrderId", false, null, "SalesOrderId");
        AssertIndex<StockMovement>(context, "IX_StockMovements_ReceivingId", false, null, "ReceivingId");
        AssertIndex<StockMovement>(context, "IX_StockMovements_ProductId_LotId", false,
            "[LotId] IS NOT NULL", "ProductId", "LotId");
        AssertIndex<StockMovement>(context, "IX_StockMovements_ProductId_CreatedAt", false, null,
            "ProductId", "CreatedAt");
    }

    private static void AssertColumns<T>(
        AppDbContext context,
        string tableName,
        params (string Column, string Type, bool Nullable)[] expected)
    {
        var entity = context.Model.FindEntityType(typeof(T))!;
        var table = StoreObjectIdentifier.Table(tableName);
        Assert.Equal(tableName, entity.GetTableName());
        var actual = entity.GetProperties()
            .Select(property => (
                Column: property.GetColumnName(table)!,
                Type: property.GetColumnType(),
                Nullable: property.IsColumnNullable(table)))
            .OrderBy(column => column.Column, StringComparer.Ordinal)
            .ToArray();
        Assert.Equal(
            expected.OrderBy(column => column.Column, StringComparer.Ordinal).ToArray(),
            actual);
        Assert.Single(entity.FindPrimaryKey()!.Properties);
    }

    private static void AssertChecks<T>(AppDbContext context, params (string Name, string Sql)[] expected)
    {
        var actual = context.GetService<IDesignTimeModel>().Model.FindEntityType(typeof(T))!.GetCheckConstraints()
            .Select(check => (check.Name!, check.Sql))
            .OrderBy(check => check.Item1, StringComparer.Ordinal)
            .ToArray();
        Assert.Equal(expected.OrderBy(check => check.Name, StringComparer.Ordinal).ToArray(), actual);
    }

    private static void AssertIndex<T>(
        AppDbContext context,
        string name,
        bool unique,
        string? filter,
        params string[] columns)
    {
        var index = Assert.Single(
            context.Model.FindEntityType(typeof(T))!.GetIndexes(),
            item => item.GetDatabaseName() == name);
        Assert.Equal(unique, index.IsUnique);
        Assert.Equal(filter, index.GetFilter());
        Assert.Equal(columns, index.Properties.Select(property => property.Name).ToArray());
    }

    private static void AssertForeignKey<T>(AppDbContext context, string property, Type principal)
    {
        var foreignKey = Assert.Single(
            context.Model.FindEntityType(typeof(T))!.GetForeignKeys(),
            item => item.Properties.Count == 1 && item.Properties[0].Name == property);
        Assert.Equal(principal, foreignKey.PrincipalEntityType.ClrType);
        Assert.Equal(DeleteBehavior.NoAction, foreignKey.DeleteBehavior);
    }

    private static AppDbContext CreateContext()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlServer(
                "Server=localhost;Database=BaoMartModelTests;Trusted_Connection=True;TrustServerCertificate=True")
            .Options;
        return new AppDbContext(options);
    }
}
