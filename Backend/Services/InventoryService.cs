using Backend.DTOs.Common;
using Backend.DTOs.Inventory;
using Backend.Models;
using Backend.Repositories;

namespace Backend.Services;

public sealed class InventoryService(IInventoryRepository repository) : IInventoryService
{
    public async Task<PageResponse<InventoryResponse>> GetInventoryPageAsync(
        int page,
        int pageSize,
        string? search,
        CancellationToken cancellationToken)
    {
        var (items, totalItems) = await repository.GetInventoryPageAsync(
            GetSkip(page, pageSize),
            pageSize,
            search?.Trim(),
            cancellationToken);
        return CreatePage(
            items.Select(ToResponse).ToArray(),
            page,
            pageSize,
            totalItems);
    }

    public async Task<InventoryResponse?> GetInventoryByProductIdAsync(
        Guid productId,
        CancellationToken cancellationToken)
    {
        var inventory = await repository.GetInventoryByProductIdAsync(
            productId,
            cancellationToken);
        return inventory is null ? null : ToResponse(inventory);
    }
    public async Task<PageResponse<StockMovementResponse>> GetMovementsPageAsync(
        int page,
        int pageSize,
        Guid? productId,
        Guid? receivingId,
        CancellationToken cancellationToken)
    {
        var (items, totalItems) = await repository.GetStockMovementsPageAsync(
            GetSkip(page, pageSize),
            pageSize,
            productId,
            receivingId,
            cancellationToken);
        return CreatePage(
            items.Select(ToResponse).ToArray(),
            page,
            pageSize,
            totalItems);
    }

    public async Task<StockMovementResponse?> GetMovementByIdAsync(
        Guid movementId,
        CancellationToken cancellationToken)
    {
        var movement = await repository.GetStockMovementByIdAsync(
            movementId,
            cancellationToken);
        return movement is null ? null : ToResponse(movement);
    }

    private static InventoryResponse ToResponse(ProductInventory inventory)
    {
        var lots = inventory.Rows
            .OrderBy(row => row.InventoryLot?.LotCode, StringComparer.OrdinalIgnoreCase)
            .ThenBy(row => row.InventoryId)
            .Select(row => new InventoryLotBalanceResponse(
                row.LotId,
                row.InventoryLot?.LotCode,
                row.InventoryLot?.ExpiryDate,
                row.InventoryLot?.SupplierId,
                row.QuantityOnHand,
                ToUtc(row.UpdatedAt)))
            .ToArray();
        return new InventoryResponse(
            inventory.Product.ProductId,
            inventory.Product.Sku,
            inventory.Product.Name,
            inventory.Rows.Sum(row => row.QuantityOnHand),
            inventory.Rows.Count == 0
                ? null
                : ToUtc(inventory.Rows.Max(row => row.UpdatedAt)),
            lots);
    }

    private static StockMovementResponse ToResponse(StockMovement movement)
    {
        return new StockMovementResponse(
            movement.StockMovementId,
            movement.ProductId,
            movement.Product.Sku,
            movement.Product.Name,
            movement.ReceivingId,
            movement.QuantityChange,
            movement.CreatedBy,
            ToUtc(movement.CreatedAt),
            movement.LotId,
            movement.InventoryLot?.LotCode,
            movement.InventoryLot?.ExpiryDate,
            movement.MovementType,
            movement.SalesOrderId);
    }

    private static DateTimeOffset ToUtc(DateTime value) =>
        new(DateTime.SpecifyKind(value, DateTimeKind.Utc));
    private static int GetSkip(int page, int pageSize) => (page - 1) * pageSize;

    private static PageResponse<T> CreatePage<T>(
        IReadOnlyList<T> items,
        int page,
        int pageSize,
        int totalItems)
    {
        return new PageResponse<T>(
            items,
            page,
            pageSize,
            totalItems,
            totalItems == 0 ? 0 : (totalItems + pageSize - 1) / pageSize);
    }
}
