using Backend.Data;
using Backend.Models;
using Microsoft.EntityFrameworkCore;

namespace Backend.Repositories;

public class CatalogRepository(AppDbContext dbContext) : ICatalogRepository
{
    public async Task<(IReadOnlyList<Category> Items, int TotalItems)> GetCategoriesPageAsync(
        int skip,
        int take,
        string? search,
        bool? isActive,
        CancellationToken cancellationToken)
    {
        var query = dbContext.Categories.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(search))
        {
            query = query.Where(category => category.Name.Contains(search));
        }

        if (isActive.HasValue)
        {
            query = query.Where(category => category.IsActive == isActive.Value);
        }

        var totalItems = await query.CountAsync(cancellationToken);
        var items = await query
            .OrderBy(category => category.Name)
            .ThenBy(category => category.CategoryId)
            .Skip(skip)
            .Take(take)
            .ToListAsync(cancellationToken);
        return (items, totalItems);
    }

    public Task<Category?> GetCategoryByIdAsync(
        Guid categoryId,
        CancellationToken cancellationToken)
    {
        return dbContext.Categories.SingleOrDefaultAsync(
            category => category.CategoryId == categoryId,
            cancellationToken);
    }

    public virtual async Task LockCategoryForExpiryPolicyAsync(
        Guid categoryId,
        CancellationToken cancellationToken)
    {
        if (!dbContext.Database.IsSqlServer())
        {
            return;
        }

        await dbContext.Categories
            .FromSqlInterpolated(
                $"SELECT * FROM [Categories] WITH (UPDLOCK, HOLDLOCK) WHERE [CategoryId] = {categoryId}")
            .AsNoTracking()
            .Select(category => category.CategoryId)
            .SingleOrDefaultAsync(cancellationToken);
    }

    public virtual async Task LockCategoriesForExpiryPolicyAsync(
        IReadOnlyCollection<Guid> categoryIds,
        CancellationToken cancellationToken)
    {
        foreach (var categoryId in categoryIds.Distinct().Order())
        {
            await LockCategoryForExpiryPolicyAsync(categoryId, cancellationToken);
        }
    }

    public async Task<IReadOnlyList<Guid>> GetProductIdsByCategoryIdAsync(
        Guid categoryId,
        CancellationToken cancellationToken)
    {
        return await dbContext.Products
            .Where(product => product.CategoryId == categoryId)
            .OrderBy(product => product.ProductId)
            .Select(product => product.ProductId)
            .ToListAsync(cancellationToken);
    }

    public virtual async Task<IReadOnlyDictionary<Guid, Guid>> GetProductCategoryIdsAsync(
        IReadOnlyCollection<Guid> productIds,
        CancellationToken cancellationToken)
    {
        if (productIds.Count == 0)
        {
            return new Dictionary<Guid, Guid>();
        }

        // Server-side projection without tracking: a tracked Product would be reused by a
        // later read in the same context and hide a CategoryId changed by another request.
        return await dbContext.Products
            .AsNoTracking()
            .Where(product => productIds.Contains(product.ProductId))
            .Select(product => new { product.ProductId, product.CategoryId })
            .ToDictionaryAsync(
                item => item.ProductId,
                item => item.CategoryId,
                cancellationToken);
    }

    public async Task<IReadOnlyDictionary<Guid, bool>> GetProductExpiryPoliciesAsync(
        IReadOnlyCollection<Guid> productIds,
        CancellationToken cancellationToken)
    {
        if (productIds.Count == 0)
        {
            return new Dictionary<Guid, bool>();
        }

        return await dbContext.Products
            .Where(product => productIds.Contains(product.ProductId))
            .Select(product => new
            {
                product.ProductId,
                product.Category.RequiresExpiryDate
            })
            .ToDictionaryAsync(
                item => item.ProductId,
                item => item.RequiresExpiryDate,
                cancellationToken);
    }

    public Task<bool> AnyProductRequiresExpiryDateAsync(
        IReadOnlyCollection<Guid> productIds,
        CancellationToken cancellationToken)
    {
        return productIds.Count == 0
            ? Task.FromResult(false)
            : dbContext.Products.AnyAsync(
                product => productIds.Contains(product.ProductId)
                    && product.Category.RequiresExpiryDate,
                cancellationToken);
    }

    public Task<bool> CategoryNameExistsAsync(
        string name,
        Guid? exceptCategoryId,
        CancellationToken cancellationToken)
    {
        return dbContext.Categories.AnyAsync(
            category => category.Name == name
                && (exceptCategoryId == null
                    || category.CategoryId != exceptCategoryId),
            cancellationToken);
    }

    public Task<bool> CategoryIsActiveAsync(
        Guid categoryId,
        CancellationToken cancellationToken)
    {
        return dbContext.Categories.AnyAsync(
            category => category.CategoryId == categoryId && category.IsActive,
            cancellationToken);
    }

    public async Task<(IReadOnlyList<Product> Items, int TotalItems)> GetProductsPageAsync(
        int skip,
        int take,
        string? search,
        Guid? categoryId,
        bool? isActive,
        CancellationToken cancellationToken)
    {
        var query = dbContext.Products
            .AsNoTracking()
            .Include(product => product.Category)
            .AsQueryable();
        if (!string.IsNullOrWhiteSpace(search))
        {
            query = query.Where(product =>
                product.Sku.Contains(search)
                || product.Name.Contains(search));
        }

        if (categoryId.HasValue)
        {
            query = query.Where(product => product.CategoryId == categoryId.Value);
        }

        if (isActive.HasValue)
        {
            query = query.Where(product => product.IsActive == isActive.Value);
        }

        var totalItems = await query.CountAsync(cancellationToken);
        var items = await query
            .OrderBy(product => product.Sku)
            .ThenBy(product => product.ProductId)
            .Skip(skip)
            .Take(take)
            .ToListAsync(cancellationToken);
        return (items, totalItems);
    }

    public virtual Task<Product?> GetProductByIdAsync(
        Guid productId,
        CancellationToken cancellationToken)
    {
        return dbContext.Products
            .Include(product => product.Category)
            .SingleOrDefaultAsync(
                product => product.ProductId == productId,
                cancellationToken);
    }

    public Task<bool> ProductSkuExistsAsync(
        string sku,
        Guid? exceptProductId,
        CancellationToken cancellationToken)
    {
        return dbContext.Products.AnyAsync(
            product => product.Sku == sku
                && (exceptProductId == null || product.ProductId != exceptProductId),
            cancellationToken);
    }

    public Task<bool> ProductBarcodeExistsAsync(
        string barcode,
        Guid? exceptProductId,
        CancellationToken cancellationToken)
    {
        return dbContext.Products.AnyAsync(
            product => product.Barcode == barcode
                && (exceptProductId == null || product.ProductId != exceptProductId),
            cancellationToken);
    }

    public async Task<(IReadOnlyList<Supplier> Items, int TotalItems)> GetSuppliersPageAsync(
        int skip,
        int take,
        string? search,
        bool? isActive,
        CancellationToken cancellationToken)
    {
        var query = dbContext.Suppliers.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(search))
        {
            query = query.Where(supplier =>
                supplier.Name.Contains(search)
                || (supplier.ContactName != null
                    && supplier.ContactName.Contains(search))
                || (supplier.Email != null && supplier.Email.Contains(search))
                || (supplier.PhoneNumber != null
                    && supplier.PhoneNumber.Contains(search)));
        }

        if (isActive.HasValue)
        {
            query = query.Where(supplier => supplier.IsActive == isActive.Value);
        }

        var totalItems = await query.CountAsync(cancellationToken);
        var items = await query
            .OrderBy(supplier => supplier.Name)
            .ThenBy(supplier => supplier.SupplierId)
            .Skip(skip)
            .Take(take)
            .ToListAsync(cancellationToken);
        return (items, totalItems);
    }

    public Task<Supplier?> GetSupplierByIdAsync(
        Guid supplierId,
        CancellationToken cancellationToken)
    {
        return dbContext.Suppliers.SingleOrDefaultAsync(
            supplier => supplier.SupplierId == supplierId,
            cancellationToken);
    }

    public Task<bool> SupplierNameExistsAsync(
        string name,
        Guid? exceptSupplierId,
        CancellationToken cancellationToken)
    {
        return dbContext.Suppliers.AnyAsync(
            supplier => supplier.Name == name
                && (exceptSupplierId == null
                    || supplier.SupplierId != exceptSupplierId),
            cancellationToken);
    }

    public void Add(Category category) => dbContext.Categories.Add(category);

    public void Add(Product product) => dbContext.Products.Add(product);

    public void Add(Supplier supplier) => dbContext.Suppliers.Add(supplier);

    public Task<int> SaveChangesAsync(CancellationToken cancellationToken)
    {
        return dbContext.SaveChangesAsync(cancellationToken);
    }
}
