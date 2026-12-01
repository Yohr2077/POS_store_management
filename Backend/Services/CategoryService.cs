using System.Data;
using Backend.Data;
using Backend.DTOs.Catalog;
using Backend.Models;
using Backend.Repositories;
using Microsoft.EntityFrameworkCore;

namespace Backend.Services;

public sealed class CategoryService(
    AppDbContext dbContext,
    ICatalogRepository repository,
    IInventoryRepository inventoryRepository) : ICategoryService
{
    public async Task<CatalogPageResponse<CategoryResponse>> GetPageAsync(
        int page,
        int pageSize,
        string? search,
        bool? isActive,
        CancellationToken cancellationToken)
    {
        var (items, totalItems) = await repository.GetCategoriesPageAsync(
            GetSkip(page, pageSize),
            pageSize,
            search,
            isActive,
            cancellationToken);
        return CreatePage(items.Select(ToResponse).ToArray(), page, pageSize, totalItems);
    }

    public async Task<CategoryResponse?> GetByIdAsync(
        Guid id,
        CancellationToken cancellationToken)
    {
        var category = await repository.GetCategoryByIdAsync(id, cancellationToken);
        return category is null ? null : ToResponse(category);
    }

    public async Task<CatalogResult<CategoryResponse>> CreateAsync(
        CategoryCreateRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (!IsValid(request.Name, request.Description))
        {
            return CatalogResult<CategoryResponse>.Failure(CatalogError.InvalidName);
        }

        if (await repository.CategoryNameExistsAsync(
            request.Name,
            exceptCategoryId: null,
            cancellationToken))
        {
            return CatalogResult<CategoryResponse>.Failure(CatalogError.DuplicateName);
        }

        var category = new Category
        {
            CategoryId = Guid.NewGuid(),
            Name = request.Name,
            Description = request.Description,
            RequiresExpiryDate = false,
            IsActive = true
        };
        repository.Add(category);
        try
        {
            await repository.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException exception)
            when (SqlServerUniqueConstraintErrors.IsUniqueViolation(exception))
        {
            return CatalogResult<CategoryResponse>.Failure(CatalogError.DuplicateName);
        }

        return CatalogResult<CategoryResponse>.Success(ToResponse(category));
    }

    public async Task<CatalogResult<CategoryResponse>> UpdateAsync(
        Guid id,
        CategoryUpdateRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (!IsValid(request.Name, request.Description))
        {
            return CatalogResult<CategoryResponse>.Failure(CatalogError.InvalidName);
        }

        await using var transaction = await dbContext.Database.BeginTransactionAsync(
            IsolationLevel.Serializable,
            cancellationToken);
        await repository.LockCategoryForExpiryPolicyAsync(id, cancellationToken);
        var category = await repository.GetCategoryByIdAsync(id, cancellationToken);
        if (category is null)
        {
            return CatalogResult<CategoryResponse>.Failure(CatalogError.NotFound);
        }

        if (!string.Equals(category.Name, request.Name, StringComparison.Ordinal)
            && await repository.CategoryNameExistsAsync(
                request.Name,
                exceptCategoryId: id,
                cancellationToken))
        {
            return CatalogResult<CategoryResponse>.Failure(CatalogError.DuplicateName);
        }

        if (!category.RequiresExpiryDate && request.RequiresExpiryDate)
        {
            var productIds = await repository.GetProductIdsByCategoryIdAsync(
                id,
                cancellationToken);
            await inventoryRepository.LockInventoriesForUpdateAsync(
                productIds,
                cancellationToken);
            if (await inventoryRepository.HasExpiryPolicyViolationForCategoryAsync(
                id,
                cancellationToken))
            {
                return CatalogResult<CategoryResponse>.Failure(
                    CatalogError.CategoryExpiryConflict);
            }
        }

        category.Name = request.Name;
        category.Description = request.Description;
        category.RequiresExpiryDate = request.RequiresExpiryDate;
        try
        {
            await repository.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        }
        catch (DbUpdateException exception)
            when (SqlServerUniqueConstraintErrors.IsUniqueViolation(exception))
        {
            return CatalogResult<CategoryResponse>.Failure(CatalogError.DuplicateName);
        }

        return CatalogResult<CategoryResponse>.Success(ToResponse(category));
    }

    public async Task<CatalogResult<CategoryResponse>> SetActiveAsync(
        Guid id,
        bool isActive,
        CancellationToken cancellationToken)
    {
        var category = await repository.GetCategoryByIdAsync(id, cancellationToken);
        if (category is null)
        {
            return CatalogResult<CategoryResponse>.Failure(CatalogError.NotFound);
        }

        category.IsActive = isActive;
        await repository.SaveChangesAsync(cancellationToken);
        return CatalogResult<CategoryResponse>.Success(ToResponse(category));
    }

    private static bool IsValid(string name, string? description)
    {
        return !string.IsNullOrWhiteSpace(name)
            && name.Length <= 100
            && (description is null || description.Length <= 500);
    }

    private static int GetSkip(int page, int pageSize)
    {
        return (int)Math.Min((long)(page - 1) * pageSize, int.MaxValue);
    }

    private static CatalogPageResponse<CategoryResponse> CreatePage(
        IReadOnlyList<CategoryResponse> items,
        int page,
        int pageSize,
        int totalItems)
    {
        var totalPages = totalItems == 0
            ? 0
            : (int)Math.Ceiling((double)totalItems / pageSize);
        return new CatalogPageResponse<CategoryResponse>(
            items,
            page,
            pageSize,
            totalItems,
            totalPages);
    }

    private static CategoryResponse ToResponse(Category category)
    {
        return new CategoryResponse(
            category.CategoryId,
            category.Name,
            category.Description,
            category.RequiresExpiryDate,
            category.IsActive);
    }
}
