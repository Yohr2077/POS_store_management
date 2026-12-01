using Backend.DTOs.Catalog;

namespace Backend.Services;

public interface ICategoryService
{
    Task<CatalogPageResponse<CategoryResponse>> GetPageAsync(
        int page,
        int pageSize,
        string? search,
        bool? isActive,
        CancellationToken cancellationToken);

    Task<CategoryResponse?> GetByIdAsync(Guid id, CancellationToken cancellationToken);

    Task<CatalogResult<CategoryResponse>> CreateAsync(
        CategoryCreateRequest request,
        CancellationToken cancellationToken);

    Task<CatalogResult<CategoryResponse>> UpdateAsync(
        Guid id,
        CategoryUpdateRequest request,
        CancellationToken cancellationToken);

    Task<CatalogResult<CategoryResponse>> SetActiveAsync(
        Guid id,
        bool isActive,
        CancellationToken cancellationToken);
}
