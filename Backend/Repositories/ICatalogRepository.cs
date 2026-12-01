using Backend.Models;

namespace Backend.Repositories;

public interface ICatalogRepository
{
    Task<(IReadOnlyList<Category> Items, int TotalItems)> GetCategoriesPageAsync(
        int skip,
        int take,
        string? search,
        bool? isActive,
        CancellationToken cancellationToken);

    Task<Category?> GetCategoryByIdAsync(
        Guid categoryId,
        CancellationToken cancellationToken);

    Task LockCategoryForExpiryPolicyAsync(
        Guid categoryId,
        CancellationToken cancellationToken);

    Task LockCategoriesForExpiryPolicyAsync(
        IReadOnlyCollection<Guid> categoryIds,
        CancellationToken cancellationToken);

    Task<IReadOnlyList<Guid>> GetProductIdsByCategoryIdAsync(
        Guid categoryId,
        CancellationToken cancellationToken);

    Task<IReadOnlyDictionary<Guid, Guid>> GetProductCategoryIdsAsync(
        IReadOnlyCollection<Guid> productIds,
        CancellationToken cancellationToken);

    Task<IReadOnlyDictionary<Guid, bool>> GetProductExpiryPoliciesAsync(
        IReadOnlyCollection<Guid> productIds,
        CancellationToken cancellationToken);

    Task<bool> AnyProductRequiresExpiryDateAsync(
        IReadOnlyCollection<Guid> productIds,
        CancellationToken cancellationToken);

    Task<bool> CategoryNameExistsAsync(
        string name,
        Guid? exceptCategoryId,
        CancellationToken cancellationToken);

    Task<bool> CategoryIsActiveAsync(
        Guid categoryId,
        CancellationToken cancellationToken);

    Task<(IReadOnlyList<Product> Items, int TotalItems)> GetProductsPageAsync(
        int skip,
        int take,
        string? search,
        Guid? categoryId,
        bool? isActive,
        CancellationToken cancellationToken);

    Task<Product?> GetProductByIdAsync(
        Guid productId,
        CancellationToken cancellationToken);

    Task<bool> ProductSkuExistsAsync(
        string sku,
        Guid? exceptProductId,
        CancellationToken cancellationToken);

    Task<bool> ProductBarcodeExistsAsync(
        string barcode,
        Guid? exceptProductId,
        CancellationToken cancellationToken);

    Task<(IReadOnlyList<Supplier> Items, int TotalItems)> GetSuppliersPageAsync(
        int skip,
        int take,
        string? search,
        bool? isActive,
        CancellationToken cancellationToken);

    Task<Supplier?> GetSupplierByIdAsync(
        Guid supplierId,
        CancellationToken cancellationToken);

    Task<bool> SupplierNameExistsAsync(
        string name,
        Guid? exceptSupplierId,
        CancellationToken cancellationToken);

    void Add(Category category);

    void Add(Product product);

    void Add(Supplier supplier);

    Task<int> SaveChangesAsync(CancellationToken cancellationToken);
}
