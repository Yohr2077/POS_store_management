using Backend.Data;
using Backend.Data.Migrations;
using Backend.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Migrations.Operations;

namespace Backend.Tests.Data;

/// <summary>
/// H1 (Task 2C-06A): unfiltered lookup indexes for the queries that run under
/// Serializable in Receiving create/update/confirm. These tests check model metadata and
/// migration operations only; they do not observe SQL Server plans or range locks.
/// </summary>
public sealed class ReceivingLookupIndexTests
{
    public static TheoryData<Type, string, string, string> LookupIndexes => new()
    {
        { typeof(Receiving), "IX_Receivings_PurchaseId_AllStatuses", "Receivings", nameof(Receiving.PurchaseId) },
        { typeof(ReceivingLine), "IX_ReceivingDetails_ReceivingId", "ReceivingDetails", nameof(ReceivingLine.ReceivingId) },
        { typeof(StockMovement), "IX_StockMovements_ReceivingId", "StockMovements", nameof(StockMovement.ReceivingId) }
    };

    [Theory]
    [MemberData(nameof(LookupIndexes))]
    public void LookupIndexIsUnfilteredNonUniqueOnTheQueriedColumn(
        Type entityType,
        string indexName,
        string tableName,
        string column)
    {
        using var context = CreateContext();
        var entity = context.Model.FindEntityType(entityType)!;
        var index = Assert.Single(entity.GetIndexes(), item => item.GetDatabaseName() == indexName);

        Assert.Equal(tableName, entity.GetTableName());
        Assert.Equal(new[] { column }, index.Properties.Select(property => property.Name).ToArray());
        Assert.False(index.IsUnique);
        Assert.Null(index.GetFilter());
    }

    [Fact]
    public void ExistingFilteredIndexesAreUnchanged()
    {
        using var context = CreateContext();
        AssertIndex<Receiving>(context, "IX_Receivings_PurchaseId", unique: true, "[Status] <> 'CANCELLED'");
        AssertIndex<ReceivingLine>(context, "IX_ReceivingDetails_ReceivingId_PurchaseLineId_Legacy", unique: true, "[LotId] IS NULL");
        AssertIndex<ReceivingLine>(context, "IX_ReceivingDetails_ReceivingId_PurchaseLineId_LotId", unique: true, "[LotId] IS NOT NULL");
        // Migration 11 adds "[ReceivingId] IS NOT NULL" so SALE rows (ReceivingId NULL) do not collide.
        AssertIndex<StockMovement>(context, "IX_StockMovements_ReceivingId_LotId", unique: true, "[LotId] IS NOT NULL AND [ReceivingId] IS NOT NULL");
        AssertIndex<StockMovement>(context, "IX_StockMovements_ReceivingId_ProductId_Legacy", unique: true, "[LotId] IS NULL AND [ReceivingId] IS NOT NULL");
        AssertIndex<Inventory>(context, "IX_Inventory_ProductId_LotId", unique: false, "[LotId] IS NOT NULL");
    }

    [Fact]
    public void MigrationUpOnlyCreatesTheThreeLookupIndexes()
    {
        var operations = new AddReceivingLookupIndexes().UpOperations;

        Assert.Equal(3, operations.Count);
        var created = operations.Cast<CreateIndexOperation>()
            .OrderBy(operation => operation.Name, StringComparer.Ordinal)
            .Select(operation => (
                operation.Name,
                operation.Table,
                Columns: string.Join(",", operation.Columns),
                operation.IsUnique,
                operation.Filter))
            .ToArray();
        Assert.Equal(
            new[]
            {
                ("IX_ReceivingDetails_ReceivingId", "ReceivingDetails", "ReceivingId", false, (string?)null),
                ("IX_Receivings_PurchaseId_AllStatuses", "Receivings", "PurchaseId", false, (string?)null),
                ("IX_StockMovements_ReceivingId", "StockMovements", "ReceivingId", false, (string?)null)
            },
            created);
    }

    [Fact]
    public void MigrationDownOnlyDropsTheThreeLookupIndexes()
    {
        var operations = new AddReceivingLookupIndexes().DownOperations;

        Assert.Equal(3, operations.Count);
        Assert.Equal(
            new[]
            {
                ("IX_ReceivingDetails_ReceivingId", "ReceivingDetails"),
                ("IX_Receivings_PurchaseId_AllStatuses", "Receivings"),
                ("IX_StockMovements_ReceivingId", "StockMovements")
            },
            operations.Cast<DropIndexOperation>()
                .OrderBy(operation => operation.Name, StringComparer.Ordinal)
                .Select(operation => (operation.Name, operation.Table!))
                .ToArray());
    }

    private static void AssertIndex<T>(AppDbContext context, string name, bool unique, string filter)
    {
        var index = Assert.Single(
            context.Model.FindEntityType(typeof(T))!.GetIndexes(),
            item => item.GetDatabaseName() == name);
        Assert.Equal(unique, index.IsUnique);
        Assert.Equal(filter, index.GetFilter());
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
