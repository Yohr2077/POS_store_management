namespace Backend.DTOs.Purchases;

/// <summary>Summary of a purchase order in a paged result.</summary>
public sealed record PurchaseListItemResponse(
    Guid PurchaseId,
    Guid SupplierId,
    string SupplierName,
    string Status,
    decimal TotalAmount,
    DateTimeOffset CreatedAt);
