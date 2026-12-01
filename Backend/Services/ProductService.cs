using System.Data;
using Backend.Data;
using Backend.DTOs.Catalog;
using Backend.Models;
using Backend.Repositories;
using Microsoft.EntityFrameworkCore;

namespace Backend.Services;

public sealed class ProductService(
    AppDbContext dbContext,
    ICatalogRepository repository,
    IInventoryRepository inventoryRepository) : IProductService
{
    private const decimal MaximumSellingPrice = 9999999999999999.99m;

    public async Task<CatalogPageResponse<ProductResponse>> GetPageAsync(
        int page,
        int pageSize,
        string? search,
        Guid? categoryId,
        bool? isActive,
        CancellationToken cancellationToken)
    {
        var (items, totalItems) = await repository.GetProductsPageAsync(
            GetSkip(page, pageSize),
            pageSize,
            search,
            categoryId,
            isActive,
            cancellationToken);
        return CreatePage(items.Select(ToResponse).ToArray(), page, pageSize, totalItems);
    }

    public async Task<ProductResponse?> GetByIdAsync(
        Guid id,
        CancellationToken cancellationToken)
    {
        var product = await repository.GetProductByIdAsync(id, cancellationToken);
        return product is null ? null : ToResponse(product);
    }

    public async Task<CatalogResult<ProductResponse>> CreateAsync(
        ProductCreateRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var unitName = request.UnitName?.Trim() ?? string.Empty;
        var inputError = Validate(request.Sku, request.Barcode, request.Name,
            request.Description, unitName, request.CategoryId, request.SellingPrice);
        if (inputError is not null)
        {
            return CatalogResult<ProductResponse>.Failure(inputError.Value);
        }

        await using var transaction = await dbContext.Database.BeginTransactionAsync(
            IsolationLevel.Serializable,
            cancellationToken);
        if (!await repository.CategoryIsActiveAsync(
            request.CategoryId,
            cancellationToken))
        {
            return CatalogResult<ProductResponse>.Failure(
                CatalogError.InactiveCategory);
        }

        var conflict = await FindProductConflictAsync(
            request.Sku,
            request.Barcode,
            exceptProductId: null,
            cancellationToken);
        if (conflict is not null)
        {
            return CatalogResult<ProductResponse>.Failure(conflict.Value);
        }

        var product = new Product
        {
            ProductId = Guid.NewGuid(),
            CategoryId = request.CategoryId,
            Sku = request.Sku,
            Barcode = request.Barcode,
            Name = request.Name,
            Description = request.Description,
            SellingPrice = request.SellingPrice,
            UnitName = unitName,
            IsActive = true
        };
        repository.Add(product);
        try
        {
            await repository.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        }
        catch (DbUpdateException exception)
            when (SqlServerUniqueConstraintErrors.IsUniqueViolation(exception))
        {
            return CatalogResult<ProductResponse>.Failure(CatalogError.Conflict);
        }

        var created = await repository.GetProductByIdAsync(
            product.ProductId,
            cancellationToken);
        return created is null
            ? CatalogResult<ProductResponse>.Failure(CatalogError.NotFound)
            : CatalogResult<ProductResponse>.Success(ToResponse(created));
    }

    public async Task<CatalogResult<ProductResponse>> UpdateAsync(
        Guid id,
        ProductUpdateRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var unitName = request.UnitName?.Trim() ?? string.Empty;
        var inputError = Validate(request.Sku, request.Barcode, request.Name,
            request.Description, unitName, request.CategoryId, request.SellingPrice);
        if (inputError is not null)
        {
            return CatalogResult<ProductResponse>.Failure(inputError.Value);
        }

        // Locking protocol shared with Receiving and CategoryService: read the current
        // CategoryId outside the transaction (no tracking, no locks), then lock the current
        // and target Categories in ascending id order, then re-read the Product.
        var preRead = await repository.GetProductCategoryIdsAsync([id], cancellationToken);
        if (!preRead.TryGetValue(id, out var preReadCategoryId))
        {
            return CatalogResult<ProductResponse>.Failure(CatalogError.NotFound);
        }

        await using var transaction = await dbContext.Database.BeginTransactionAsync(
            IsolationLevel.Serializable,
            cancellationToken);
        await repository.LockCategoriesForExpiryPolicyAsync(
            [preReadCategoryId, request.CategoryId],
            cancellationToken);
        // First tracked load in this context, so it reflects the database, not a stale entity.
        var product = await repository.GetProductByIdAsync(id, cancellationToken);
        if (product is null)
        {
            return CatalogResult<ProductResponse>.Failure(CatalogError.NotFound);
        }

        if (product.CategoryId != preReadCategoryId)
        {
            return CatalogResult<ProductResponse>.Failure(CatalogError.ProductCategoryChanged);
        }

        if (request.CategoryId != product.CategoryId)
        {
            var targetCategory = await repository.GetCategoryByIdAsync(
                request.CategoryId,
                cancellationToken);
            if (targetCategory is null || !targetCategory.IsActive)
            {
                return CatalogResult<ProductResponse>.Failure(
                    CatalogError.InactiveCategory);
            }

            await inventoryRepository.LockInventoriesForUpdateAsync(
                [id],
                cancellationToken);
            if (targetCategory.RequiresExpiryDate
                && await inventoryRepository.HasExpiryPolicyViolationForProductAsync(
                    id,
                    cancellationToken))
            {
                return CatalogResult<ProductResponse>.Failure(
                    CatalogError.ProductExpiryConflict);
            }
        }

        var conflict = await FindProductConflictAsync(
            request.Sku,
            request.Barcode,
            id,
            cancellationToken);
        if (conflict is not null)
        {
            return CatalogResult<ProductResponse>.Failure(conflict.Value);
        }

        product.CategoryId = request.CategoryId;
        product.Sku = request.Sku;
        product.Barcode = request.Barcode;
        product.Name = request.Name;
        product.Description = request.Description;
        product.SellingPrice = request.SellingPrice;
        product.UnitName = unitName;
        try
        {
            await repository.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        }
        catch (DbUpdateException exception)
            when (SqlServerUniqueConstraintErrors.IsUniqueViolation(exception))
        {
            return CatalogResult<ProductResponse>.Failure(CatalogError.Conflict);
        }

        var updated = await repository.GetProductByIdAsync(id, cancellationToken);
        return updated is null
            ? CatalogResult<ProductResponse>.Failure(CatalogError.NotFound)
            : CatalogResult<ProductResponse>.Success(ToResponse(updated));
    }

    public async Task<CatalogResult<ProductResponse>> SetActiveAsync(
        Guid id,
        bool isActive,
        CancellationToken cancellationToken)
    {
        var product = await repository.GetProductByIdAsync(id, cancellationToken);
        if (product is null)
        {
            return CatalogResult<ProductResponse>.Failure(CatalogError.NotFound);
        }

        product.IsActive = isActive;
        await repository.SaveChangesAsync(cancellationToken);
        return CatalogResult<ProductResponse>.Success(ToResponse(product));
    }

    private async Task<CatalogError?> FindProductConflictAsync(
        string sku,
        string? barcode,
        Guid? exceptProductId,
        CancellationToken cancellationToken)
    {
        if (await repository.ProductSkuExistsAsync(
            sku,
            exceptProductId,
            cancellationToken))
        {
            return CatalogError.DuplicateSku;
        }

        if (barcode is not null
            && await repository.ProductBarcodeExistsAsync(
                barcode,
                exceptProductId,
                cancellationToken))
        {
            return CatalogError.DuplicateBarcode;
        }

        return null;
    }

    private static CatalogError? Validate(
        string sku,
        string? barcode,
        string name,
        string? description,
        string unitName,
        Guid categoryId,
        decimal sellingPrice)
    {
        if (string.IsNullOrWhiteSpace(sku) || sku.Length > 50)
        {
            return CatalogError.InvalidSku;
        }

        if (barcode is not null
            && (string.IsNullOrWhiteSpace(barcode) || barcode.Length > 100))
        {
            return CatalogError.InvalidSku;
        }

        if (string.IsNullOrWhiteSpace(name)
            || name.Length > 200
            || (description is not null && description.Length > 500))
        {
            return CatalogError.InvalidName;
        }

        if (string.IsNullOrWhiteSpace(unitName) || unitName.Length > 50)
        {
            return CatalogError.InvalidUnitName;
        }

        if (categoryId == Guid.Empty)
        {
            return CatalogError.InvalidCategory;
        }

        if (sellingPrice < 0 || sellingPrice > MaximumSellingPrice)
        {
            return CatalogError.InvalidPrice;
        }

        return null;
    }

    private static int GetSkip(int page, int pageSize)
    {
        return (int)Math.Min((long)(page - 1) * pageSize, int.MaxValue);
    }

    private static CatalogPageResponse<ProductResponse> CreatePage(
        IReadOnlyList<ProductResponse> items,
        int page,
        int pageSize,
        int totalItems)
    {
        var totalPages = totalItems == 0
            ? 0
            : (int)Math.Ceiling((double)totalItems / pageSize);
        return new CatalogPageResponse<ProductResponse>(
            items,
            page,
            pageSize,
            totalItems,
            totalPages);
    }

    private static ProductResponse ToResponse(Product product)
    {
        return new ProductResponse(
            product.ProductId,
            product.Sku,
            product.Barcode,
            product.Name,
            product.Description,
            product.CategoryId,
            product.Category.Name,
            product.SellingPrice,
            product.UnitName,
            product.IsActive);
    }
}
