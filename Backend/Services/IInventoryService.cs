using Backend.DTOs.Common;
using Backend.DTOs.Inventory;

namespace Backend.Services;

public interface IInventoryService
{
    Task<PageResponse<InventoryResponse>> GetInventoryPageAsync(
        int page,
        int pageSize,
        string? search,
        CancellationToken cancellationToken);

    Task<InventoryResponse?> GetInventoryByProductIdAsync(
        Guid productId,
        CancellationToken cancellationToken);

    Task<PageResponse<StockMovementResponse>> GetMovementsPageAsync(
        int page,
        int pageSize,
        Guid? productId,
        Guid? receivingId,
        CancellationToken cancellationToken);

    Task<StockMovementResponse?> GetMovementByIdAsync(
        Guid movementId,
        CancellationToken cancellationToken);
}
