using Backend.Data;
using Backend.Models;
using Backend.Tests.Helpers;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace Backend.Tests.Data;

/// <summary>
/// TC-05 on SQLite: the Inventory.Version concurrency token stops a stale update from
/// silently overwriting a newer one. The SQL Server variant lives in SqlServerConcurrencyTests.
/// </summary>
public sealed class InventoryConcurrencyTokenTests
{
    static InventoryConcurrencyTokenTests()
    {
        SqliteTestProvider.Initialize();
    }

    [Fact]
    public async Task StaleInventoryVersionCannotOverwriteANewerUpdate()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        SqliteTestProvider.RegisterEmailCollation(connection);
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlite(connection)
            .Options;
        var inventoryId = await SeedInventoryAsync(options);

        await using var first = new AppDbContext(options);
        await using var second = new AppDbContext(options);
        var firstRow = await first.Inventory.SingleAsync(row => row.InventoryId == inventoryId);
        var secondRow = await second.Inventory.SingleAsync(row => row.InventoryId == inventoryId);
        var originalVersion = firstRow.Version;

        firstRow.QuantityOnHand += 1m;
        firstRow.Version = Guid.NewGuid();
        await first.SaveChangesAsync();
        secondRow.QuantityOnHand += 2m;
        secondRow.Version = Guid.NewGuid();

        await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() => second.SaveChangesAsync());
        await using var verify = new AppDbContext(options);
        var stored = await verify.Inventory.SingleAsync(row => row.InventoryId == inventoryId);
        Assert.Equal(6m, stored.QuantityOnHand);
        Assert.Equal(firstRow.Version, stored.Version);
        Assert.NotEqual(originalVersion, stored.Version);
    }

    private static async Task<Guid> SeedInventoryAsync(DbContextOptions<AppDbContext> options)
    {
        await using var db = new AppDbContext(options);
        await db.Database.EnsureCreatedAsync();
        var category = new Category { CategoryId = Guid.NewGuid(), Name = "Token", IsActive = true };
        var supplier = new Supplier { SupplierId = Guid.NewGuid(), Name = "Token", IsActive = true };
        var product = new Product
        {
            ProductId = Guid.NewGuid(),
            CategoryId = category.CategoryId,
            Sku = "TOKEN-1",
            Name = "Token product",
            SellingPrice = 1m,
            UnitName = "piece",
            IsActive = true
        };
        var lot = new InventoryLot
        {
            LotId = Guid.NewGuid(),
            ProductId = product.ProductId,
            SupplierId = supplier.SupplierId,
            LotCode = "LOT-TOKEN",
            CreatedAt = DateTime.UtcNow
        };
        var inventory = new Inventory
        {
            InventoryId = Guid.NewGuid(),
            ProductId = product.ProductId,
            LotId = lot.LotId,
            QuantityOnHand = 5m,
            UpdatedAt = DateTime.UtcNow
        };
        db.AddRange(category, supplier, product, lot, inventory);
        await db.SaveChangesAsync();
        return inventory.InventoryId;
    }
}
