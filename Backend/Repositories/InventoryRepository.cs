using Backend.Data;
using Backend.Models;
using Microsoft.EntityFrameworkCore;

namespace Backend.Repositories;

public sealed class InventoryRepository(AppDbContext dbContext) : IInventoryRepository
{
    public async Task<(IReadOnlyList<ProductInventory> Items, int TotalItems)> GetInventoryPageAsync(
        int skip,
        int take,
        string? search,
        CancellationToken cancellationToken)
    {
        var products = dbContext.Products
            .AsNoTracking()
            .Where(product => dbContext.Inventory.Any(
                inventory => inventory.ProductId == product.ProductId));
        if (!string.IsNullOrWhiteSpace(search))
        {
            products = products.Where(product =>
                product.Name.Contains(search)
                || product.Sku.Contains(search));
        }

        var totalItems = await products.CountAsync(cancellationToken);
        var page = await products
            .OrderBy(product => product.Sku)
            .ThenBy(product => product.ProductId)
            .Skip(skip)
            .Take(take)
            .ToListAsync(cancellationToken);

        var productIds = page.Select(product => product.ProductId).ToArray();
        var rows = await dbContext.Inventory
            .AsNoTracking()
            .Include(inventory => inventory.InventoryLot)
            .Where(inventory => productIds.Contains(inventory.ProductId))
            .ToListAsync(cancellationToken);
        var rowsByProduct = rows.ToLookup(inventory => inventory.ProductId);

        return (
            page.Select(product => new ProductInventory(
                product,
                rowsByProduct[product.ProductId].ToArray())).ToArray(),
            totalItems);
    }

    public async Task<ProductInventory?> GetInventoryByProductIdAsync(
        Guid productId,
        CancellationToken cancellationToken)
    {
        var product = await dbContext.Products
            .AsNoTracking()
            .SingleOrDefaultAsync(item => item.ProductId == productId, cancellationToken);
        if (product is null)
        {
            return null;
        }

        var rows = await dbContext.Inventory
            .AsNoTracking()
            .Include(inventory => inventory.InventoryLot)
            .Where(inventory => inventory.ProductId == productId)
            .ToListAsync(cancellationToken);
        return new ProductInventory(product, rows);
    }
    public Task<Product?> GetProductByIdAsync(
        Guid productId,
        CancellationToken cancellationToken)
    {
        return dbContext.Products.AsNoTracking().SingleOrDefaultAsync(
            product => product.ProductId == productId,
            cancellationToken);
    }

    public async Task<IReadOnlyList<Inventory>> GetLotInventoriesByProductIdsAsync(
        IReadOnlyCollection<Guid> productIds,
        CancellationToken cancellationToken)
    {
        // The literal LotId IS NOT NULL predicate lets SQL Server use the filtered index
        // IX_Inventory_ProductId_LotId; without it the query cannot use either filtered
        // Inventory index and scans the table under Serializable.
        return await dbContext.Inventory
            .Where(inventory => productIds.Contains(inventory.ProductId)
                && inventory.LotId != null)
            .ToListAsync(cancellationToken);
    }

    public async Task LockInventoriesForUpdateAsync(
        IReadOnlyCollection<Guid> productIds,
        CancellationToken cancellationToken)
    {
        if (!dbContext.Database.IsSqlServer())
        {
            return;
        }

        foreach (var productId in productIds.Order())
        {
            await dbContext.Inventory
                .FromSqlInterpolated(
                    $"SELECT * FROM [Inventory] WITH (UPDLOCK, HOLDLOCK, INDEX([IX_Inventory_ProductId_Legacy])) WHERE [ProductId] = {productId} AND [LotId] IS NULL")
                .AsNoTracking()
                .Select(inventory => inventory.InventoryId)
                .ToListAsync(cancellationToken);
            await dbContext.Inventory
                .FromSqlInterpolated(
                    $"SELECT * FROM [Inventory] WITH (UPDLOCK, HOLDLOCK, INDEX([IX_Inventory_ProductId_LotId])) WHERE [ProductId] = {productId} AND [LotId] IS NOT NULL")
                .AsNoTracking()
                .Select(inventory => inventory.InventoryId)
                .ToListAsync(cancellationToken);
        }
    }

    public Task<bool> HasExpiryPolicyViolationForCategoryAsync(
        Guid categoryId,
        CancellationToken cancellationToken)
    {
        return dbContext.Inventory.AnyAsync(
            inventory => inventory.Product.CategoryId == categoryId
                && inventory.QuantityOnHand > 0
                && (inventory.LotId == null
                    || inventory.InventoryLot == null
                    || inventory.InventoryLot.ExpiryDate == null),
            cancellationToken);
    }

    public Task<bool> HasExpiryPolicyViolationForProductAsync(
        Guid productId,
        CancellationToken cancellationToken)
    {
        return dbContext.Inventory.AnyAsync(
            inventory => inventory.ProductId == productId
                && inventory.QuantityOnHand > 0
                && (inventory.LotId == null
                    || inventory.InventoryLot == null
                    || inventory.InventoryLot.ExpiryDate == null),
            cancellationToken);
    }

    public async Task<(IReadOnlyList<StockMovement> Items, int TotalItems)> GetStockMovementsPageAsync(
        int skip,
        int take,
        Guid? productId,
        Guid? receivingId,
        CancellationToken cancellationToken)
    {
        var query = dbContext.StockMovements
            .AsNoTracking()
            .Include(movement => movement.Product)
            .Include(movement => movement.InventoryLot)
            .AsQueryable();
        if (productId.HasValue)
        {
            query = query.Where(movement => movement.ProductId == productId.Value);
        }

        if (receivingId.HasValue)
        {
            query = query.Where(movement => movement.ReceivingId == receivingId.Value);
        }

        var totalItems = await query.CountAsync(cancellationToken);
        var items = await query
            .OrderByDescending(movement => movement.CreatedAt)
            .ThenBy(movement => movement.StockMovementId)
            .Skip(skip)
            .Take(take)
            .ToListAsync(cancellationToken);
        return (items, totalItems);
    }

    public Task<StockMovement?> GetStockMovementByIdAsync(
        Guid movementId,
        CancellationToken cancellationToken)
    {
        return dbContext.StockMovements
            .AsNoTracking()
            .Include(movement => movement.Product)
            .Include(movement => movement.InventoryLot)
            .SingleOrDefaultAsync(
                movement => movement.StockMovementId == movementId,
                cancellationToken);
    }

    public void Add(Inventory inventory) => dbContext.Inventory.Add(inventory);

    public void Add(StockMovement movement) => dbContext.StockMovements.Add(movement);

    public Task<int> SaveChangesAsync(CancellationToken cancellationToken)
    {
        return dbContext.SaveChangesAsync(cancellationToken);
    }
}
