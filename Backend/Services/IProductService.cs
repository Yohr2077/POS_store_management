using Backend.DTOs.Catalog;

namespace Backend.Services;

public interface IProductService
{
    Task<CatalogPageResponse<ProductResponse>> GetPageAsync(
        int page,
        int pageSize,
        string? search,
        Guid? categoryId,
        bool? isActive,
        CancellationToken cancellationToken);

    Task<ProductResponse?> GetByIdAsync(Guid id, CancellationToken cancellationToken);

    Task<CatalogResult<ProductResponse>> CreateAsync(
        ProductCreateRequest request,
        CancellationToken cancellationToken);

    Task<CatalogResult<ProductResponse>> UpdateAsync(
        Guid id,
        ProductUpdateRequest request,
        CancellationToken cancellationToken);

    Task<CatalogResult<ProductResponse>> SetActiveAsync(
        Guid id,
        bool isActive,
        CancellationToken cancellationToken);
}
