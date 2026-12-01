using Backend.DTOs.Common;
using Backend.DTOs.Purchases;

namespace Backend.Services;

public interface IPurchasingService
{
    Task<PageResponse<PurchaseListItemResponse>> GetPurchasesPageAsync(
        int page,
        int pageSize,
        string? search,
        string? status,
        CancellationToken cancellationToken);

    Task<PurchaseResponse?> GetPurchaseByIdAsync(
        Guid purchaseId,
        CancellationToken cancellationToken);

    Task<PurchasingResult<PurchaseResponse>> CreatePurchaseAsync(
        CreatePurchaseRequest request,
        Guid actorUserId,
        CancellationToken cancellationToken);

    Task<PurchasingResult<PurchaseResponse>> UpdatePurchaseAsync(
        Guid purchaseId,
        UpdatePurchaseRequest request,
        CancellationToken cancellationToken);

    Task<PurchasingResult<PurchaseResponse>> UpdatePurchaseStatusAsync(
        Guid purchaseId,
        string status,
        CancellationToken cancellationToken);
}
