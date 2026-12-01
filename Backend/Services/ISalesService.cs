using Backend.DTOs.Common;
using Backend.DTOs.Sales;

namespace Backend.Services;

public interface ISalesService
{
    Task<SalesResult<SalesOrderResponse>> CheckoutAsync(
        CheckoutRequest request,
        Guid actorUserId,
        CancellationToken cancellationToken);

    /// <summary>ADMIN and MANAGER see all orders; other roles only their own.</summary>
    Task<SalesResult<PageResponse<SalesOrderListItemResponse>>> GetSalesOrdersPageAsync(
        Guid actorUserId,
        int page,
        int pageSize,
        CancellationToken cancellationToken);

    /// <summary>NotFound when the order does not exist or belongs to another cashier.</summary>
    Task<SalesResult<SalesOrderResponse>> GetSalesOrderAsync(
        Guid actorUserId,
        Guid salesOrderId,
        CancellationToken cancellationToken);

    Task<PageResponse<PosProductResponse>> GetPosProductsPageAsync(
        int page,
        int pageSize,
        string? search,
        string? barcode,
        CancellationToken cancellationToken);
}
