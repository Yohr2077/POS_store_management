namespace Backend.DTOs.Inventory;

/// <summary>
/// An immutable inventory movement with its source and lot. QuantityChange is always
/// positive; MovementType (RECEIPT or SALE) gives the direction. ReceivingId is set for
/// RECEIPT and SalesOrderId for SALE.
/// </summary>
public sealed record StockMovementResponse(
    Guid StockMovementId,
    Guid ProductId,
    string Sku,
    string ProductName,
    Guid? ReceivingId,
    decimal QuantityChange,
    Guid CreatedBy,
    DateTimeOffset CreatedAt,
    Guid? LotId,
    string? LotCode,
    DateOnly? ExpiryDate,
    string MovementType,
    Guid? SalesOrderId);
