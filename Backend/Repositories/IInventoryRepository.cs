using Backend.Models;

namespace Backend.Repositories;

/// <summary>A product with all of its inventory rows (one per lot, plus any legacy row).</summary>
public sealed record ProductInventory(Product Product, IReadOnlyList<Inventory> Rows);

public interface IInventoryRepository
{
    Task<(IReadOnlyList<ProductInventory> Items, int TotalItems)> GetInventoryPageAsync(
        int skip,
        int take,
        string? search,
        CancellationToken cancellationToken);

    Task<ProductInventory?> GetInventoryByProductIdAsync(
        Guid productId,
        CancellationToken cancellationToken);

    Task<Product?> GetProductByIdAsync(
        Guid productId,
        CancellationToken cancellationToken);

    /// <summary>Lot inventory rows (LotId not null) for the products, tracked for update.</summary>
    Task<IReadOnlyList<Inventory>> GetLotInventoriesByProductIdsAsync(
        IReadOnlyCollection<Guid> productIds,
        CancellationToken cancellationToken);

    Task LockInventoriesForUpdateAsync(
        IReadOnlyCollection<Guid> productIds,
        CancellationToken cancellationToken);

    Task<bool> HasExpiryPolicyViolationForCategoryAsync(
        Guid categoryId,
        CancellationToken cancellationToken);

    Task<bool> HasExpiryPolicyViolationForProductAsync(
        Guid productId,
        CancellationToken cancellationToken);

    Task<(IReadOnlyList<StockMovement> Items, int TotalItems)> GetStockMovementsPageAsync(
        int skip,
        int take,
        Guid? productId,
        Guid? receivingId,
        CancellationToken cancellationToken);

    Task<StockMovement?> GetStockMovementByIdAsync(
        Guid movementId,
        CancellationToken cancellationToken);

    void Add(Inventory inventory);

    void Add(StockMovement movement);

    Task<int> SaveChangesAsync(CancellationToken cancellationToken);
}
