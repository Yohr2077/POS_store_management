namespace Backend.DTOs.Receivings;

/// <summary>A received quantity alongside its source purchase line and lot.</summary>
public sealed record ReceivingLineResponse(
    Guid ReceivingLineId,
    Guid PurchaseLineId,
    Guid ProductId,
    string ProductName,
    string Sku,
    decimal OrderedQuantity,
    decimal ActualReceivedQuantity,
    string? LotCode,
    DateOnly? ExpiryDate);
