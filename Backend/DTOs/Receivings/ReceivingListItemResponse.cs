namespace Backend.DTOs.Receivings;

/// <summary>Summary of a receiving document in a paged result.</summary>
public sealed record ReceivingListItemResponse(
    Guid ReceivingId,
    Guid PurchaseId,
    string SupplierName,
    string Status,
    DateTimeOffset CreatedAt,
    DateTimeOffset? ConfirmedAt);
