using Backend.Models;

namespace Backend.Repositories;

public interface IPurchasingRepository
{
    Task<(IReadOnlyList<PurchaseOrder> Items, int TotalItems)> GetPurchasesPageAsync(
        int skip,
        int take,
        string? search,
        string? status,
        CancellationToken cancellationToken);

    Task<PurchaseOrder?> GetPurchaseForUpdateAsync(
        Guid purchaseId,
        CancellationToken cancellationToken);

    Task<PurchaseOrder?> GetPurchaseReadOnlyAsync(
        Guid purchaseId,
        CancellationToken cancellationToken);

    Task LockPurchaseForUpdateAsync(
        Guid purchaseId,
        CancellationToken cancellationToken);

    Task<Supplier?> GetSupplierByIdAsync(
        Guid supplierId,
        CancellationToken cancellationToken);

    Task<IReadOnlyList<Product>> GetProductsByIdsAsync(
        IReadOnlyCollection<Guid> productIds,
        CancellationToken cancellationToken);

    Task<(IReadOnlyList<Receiving> Items, int TotalItems)> GetReceivingsPageAsync(
        int skip,
        int take,
        string? status,
        CancellationToken cancellationToken);

    Task<Receiving?> GetReceivingForUpdateAsync(
        Guid receivingId,
        CancellationToken cancellationToken);

    Task<Receiving?> GetReceivingReadOnlyAsync(
        Guid receivingId,
        CancellationToken cancellationToken);

    Task<InventoryLot?> GetInventoryLotForUpdateAsync(
        Guid productId,
        Guid supplierId,
        string lotCode,
        CancellationToken cancellationToken);

    Task LockReceivingForUpdateAsync(
        Guid receivingId,
        CancellationToken cancellationToken);

    Task<bool> HasMovementsForReceivingAsync(
        Guid receivingId,
        CancellationToken cancellationToken);

    void Add(PurchaseOrder purchase);

    void Add(Receiving receiving);

    void Add(InventoryLot lot);

    /// <summary>Stops tracking a lot whose insert failed.</summary>
    void Detach(InventoryLot lot);

    /// <summary>
    /// True only when the exception is a unique violation of the InventoryLot identity
    /// index (ProductId, SupplierId, LotCode).
    /// </summary>
    bool IsInventoryLotIdentityViolation(Microsoft.EntityFrameworkCore.DbUpdateException exception);

    void RemoveRange(IEnumerable<ReceivingLine> lines);

    Task RemoveRangeAsync(
        IReadOnlyCollection<PurchaseOrderLine> lines,
        CancellationToken cancellationToken);

    void AddRange(IEnumerable<PurchaseOrderLine> lines);

    Task<int> SaveChangesAsync(CancellationToken cancellationToken);
}
