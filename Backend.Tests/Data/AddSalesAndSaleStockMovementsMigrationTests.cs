using Backend.Data.Migrations;
using Microsoft.EntityFrameworkCore.Migrations.Operations;

namespace Backend.Tests.Data;

/// <summary>
/// Structure of migration 11 (AddSalesAndSaleStockMovements). Operations are inspected
/// only; the migration is not applied to any database.
/// </summary>
public sealed class AddSalesAndSaleStockMovementsMigrationTests
{
    private static IReadOnlyList<MigrationOperation> Up => new AddSalesAndSaleStockMovements().UpOperations;

    private static IReadOnlyList<MigrationOperation> Down => new AddSalesAndSaleStockMovements().DownOperations;

    [Fact]
    public void MovementTypeIsAddedNullableBackfilledAsReceiptThenRequired()
    {
        var add = IndexOf(Up, op => op is AddColumnOperation { Name: "MovementType" } column && column.IsNullable);
        var backfill = IndexOf(Up, op => op is SqlOperation sql
            && sql.Sql.Contains("UPDATE [StockMovements] SET [MovementType] = N''RECEIPT'' WHERE [MovementType] IS NULL", StringComparison.Ordinal)
            && sql.Sql.StartsWith("EXEC(", StringComparison.Ordinal));
        var require = IndexOf(Up, op => op is AlterColumnOperation { Name: "MovementType" } column && !column.IsNullable);
        var check = IndexOf(Up, op => op is AddCheckConstraintOperation { Name: "CK_StockMovements_MovementType_Source" });

        Assert.True(add < backfill && backfill < require && require < check);
        var addOperation = (AddColumnOperation)Up[add];
        Assert.Null(addOperation.DefaultValue);
    }

    [Fact]
    public void ReceivingIdDependenciesAreDroppedAroundTheNullabilityChangeInBothDirections()
    {
        foreach (var (operations, nullable) in new[] { (Up, true), (Down, false) })
        {
            var dropFk = IndexOf(operations, op => op is DropForeignKeyOperation { Name: "FK_StockMovements_Receivings_ReceivingId" });
            var dropIndex = IndexOf(operations, op => op is DropIndexOperation { Name: "IX_StockMovements_ReceivingId" });
            var alter = IndexOf(operations, op => op is AlterColumnOperation { Name: "ReceivingId" } column && column.IsNullable == nullable);
            var createIndex = IndexOf(operations, op => op is CreateIndexOperation { Name: "IX_StockMovements_ReceivingId" });
            var addFk = IndexOf(operations, op => op is AddForeignKeyOperation { Name: "FK_StockMovements_Receivings_ReceivingId" });

            Assert.True(dropFk < alter && dropIndex < alter && alter < createIndex && alter < addFk);
            Assert.Null(((AlterColumnOperation)operations[alter]).DefaultValue);
        }
    }

    [Fact]
    public void UpCreatesTheFourSalesTablesAndReplacesReceiptIndexesWithReceivingIdFilters()
    {
        var tables = Up.OfType<CreateTableOperation>().Select(table => table.Name).Order(StringComparer.Ordinal).ToArray();
        Assert.Equal(new[] { "Payments", "SalesOrderLineLots", "SalesOrderLines", "SalesOrders" }, tables);

        var receiptIndexes = Up.OfType<CreateIndexOperation>()
            .Where(index => index.Name is "IX_StockMovements_ReceivingId_LotId" or "IX_StockMovements_ReceivingId_ProductId_Legacy")
            .ToArray();
        Assert.Equal(2, receiptIndexes.Length);
        Assert.All(receiptIndexes, index => Assert.Contains("[ReceivingId] IS NOT NULL", index.Filter));
        Assert.Contains(Up, op => op is CreateIndexOperation { Name: "IX_StockMovements_SalesOrderId_LotId", IsUnique: true });
        Assert.DoesNotContain(Up, op => op is DropTableOperation or DropColumnOperation);
        Assert.DoesNotContain(Up.OfType<SqlOperation>(), sql =>
            sql.Sql.Contains("DELETE", StringComparison.OrdinalIgnoreCase)
            || sql.Sql.Contains("TRUNCATE", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void DownRefusesToDeleteSalesDataBeforeDroppingAnything()
    {
        var guard = Assert.IsType<SqlOperation>(Down[0]);
        Assert.Contains("THROW 51100", guard.Sql);
        Assert.Contains("[dbo].[SalesOrders]", guard.Sql);
        Assert.Contains("[MovementType] <> N'RECEIPT' OR [ReceivingId] IS NULL", guard.Sql);

        var firstDrop = IndexOf(Down, op => op is DropTableOperation);
        Assert.True(firstDrop > 0);
        Assert.Equal(
            new[] { "Payments", "SalesOrderLineLots", "SalesOrderLines", "SalesOrders" },
            Down.OfType<DropTableOperation>().Select(table => table.Name).ToArray());

        var restored = Down.OfType<CreateIndexOperation>()
            .Where(index => index.Name is "IX_StockMovements_ReceivingId_LotId" or "IX_StockMovements_ReceivingId_ProductId_Legacy")
            .ToDictionary(index => index.Name, index => index.Filter);
        Assert.Equal("[LotId] IS NOT NULL", restored["IX_StockMovements_ReceivingId_LotId"]);
        Assert.Equal("[LotId] IS NULL", restored["IX_StockMovements_ReceivingId_ProductId_Legacy"]);
    }

    private static int IndexOf(IReadOnlyList<MigrationOperation> operations, Func<MigrationOperation, bool> predicate)
    {
        for (var i = 0; i < operations.Count; i++)
        {
            if (predicate(operations[i]))
            {
                return i;
            }
        }

        Assert.Fail("Expected migration operation was not found.");
        return -1;
    }
}
