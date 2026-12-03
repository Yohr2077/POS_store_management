namespace Backend.DTOs.Inventory;

/// <summary>Current on-hand quantity for one product: the sum of its inventory rows.</summary>
public sealed record InventoryResponse(
    Guid ProductId,
    string Sku,
    string ProductName,
    decimal QuantityOnHand,
    DateTimeOffset? UpdatedAt,
    IReadOnlyList<InventoryLotBalanceResponse> Lots);

/// <summary>On-hand balance of one inventory row. LotId is null only for legacy rows.</summary>
public sealed record InventoryLotBalanceResponse(
    Guid? LotId,
    string? LotCode,
    DateOnly? ExpiryDate,
    Guid? SupplierId,
    decimal QuantityOnHand,
    DateTimeOffset UpdatedAt);
