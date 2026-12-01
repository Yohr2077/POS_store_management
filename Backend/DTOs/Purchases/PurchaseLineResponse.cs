namespace Backend.DTOs.Purchases;

/// <summary>A product line and its immutable purchase-time snapshots.</summary>
public sealed record PurchaseLineResponse(
    Guid PurchaseLineId,
    Guid ProductId,
    string ProductName,
    string Sku,
    decimal OrderedQuantity,
    decimal UnitCost,
    decimal LineTotal);
