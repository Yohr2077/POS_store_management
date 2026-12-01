using Backend.DTOs.Common;
using Backend.DTOs.Receivings;

namespace Backend.Services;

public interface IReceivingService
{
    Task<PageResponse<ReceivingListItemResponse>> GetReceivingsPageAsync(
        int page,
        int pageSize,
        string? status,
        CancellationToken cancellationToken);

    Task<ReceivingResponse?> GetReceivingByIdAsync(
        Guid receivingId,
        CancellationToken cancellationToken);

    Task<PurchasingResult<ReceivingResponse>> CreateReceivingAsync(
        Guid purchaseId,
        CreateReceivingRequest request,
        Guid actorUserId,
        CancellationToken cancellationToken);

    Task<PurchasingResult<ReceivingResponse>> UpdateReceivingAsync(
        Guid receivingId,
        UpdateReceivingRequest request,
        CancellationToken cancellationToken);

    Task<PurchasingResult<ReceivingResponse>> CancelDraftReceivingAsync(
        Guid receivingId,
        CancellationToken cancellationToken);

    Task<PurchasingResult<ReceivingResponse>> CancelZeroReceiptAsync(
        Guid receivingId,
        CancellationToken cancellationToken);

    Task<PurchasingResult<ReceivingResponse>> ConfirmReceivingAsync(
        Guid receivingId,
        Guid actorUserId,
        CancellationToken cancellationToken);
}
