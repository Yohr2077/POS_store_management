namespace Backend.DTOs.Receivings;

/// <summary>Receiving details and confirmation metadata.</summary>
public sealed record ReceivingResponse(
    Guid ReceivingId,
    Guid PurchaseId,
    string SupplierName,
    string Status,
    IReadOnlyList<ReceivingLineResponse> Lines,
    DateTimeOffset CreatedAt,
    Guid CreatedBy,
    DateTimeOffset? ConfirmedAt,
    Guid? ConfirmedBy);
