using Backend.DTOs.Catalog;

namespace Backend.Services;

public interface ISupplierService
{
    Task<CatalogPageResponse<SupplierResponse>> GetPageAsync(
        int page,
        int pageSize,
        string? search,
        bool? isActive,
        CancellationToken cancellationToken);

    Task<SupplierResponse?> GetByIdAsync(Guid id, CancellationToken cancellationToken);

    Task<CatalogResult<SupplierResponse>> CreateAsync(
        SupplierCreateRequest request,
        CancellationToken cancellationToken);

    Task<CatalogResult<SupplierResponse>> UpdateAsync(
        Guid id,
        SupplierUpdateRequest request,
        CancellationToken cancellationToken);

    Task<CatalogResult<SupplierResponse>> SetActiveAsync(
        Guid id,
        bool isActive,
        CancellationToken cancellationToken);
}
