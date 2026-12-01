namespace Backend.DTOs.Purchases;

/// <summary>Purchase order details, total amount, and receiving status.</summary>
public sealed record PurchaseResponse(
    Guid PurchaseId,
    Guid SupplierId,
    string SupplierName,
    string Status,
    IReadOnlyList<PurchaseLineResponse> Lines,
    decimal TotalAmount,
    Guid? ReceivingId,
    DateTimeOffset CreatedAt,
    Guid CreatedBy);
