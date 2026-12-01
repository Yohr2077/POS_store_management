using System.ComponentModel.DataAnnotations;
using Backend.DTOs.Catalog;
using Backend.Models;
using Backend.Repositories;
using Microsoft.EntityFrameworkCore;

namespace Backend.Services;

public sealed class SupplierService(ICatalogRepository repository) : ISupplierService
{
    private static readonly EmailAddressAttribute EmailValidator = new();

    public async Task<CatalogPageResponse<SupplierResponse>> GetPageAsync(
        int page,
        int pageSize,
        string? search,
        bool? isActive,
        CancellationToken cancellationToken)
    {
        var (items, totalItems) = await repository.GetSuppliersPageAsync(
            GetSkip(page, pageSize),
            pageSize,
            search,
            isActive,
            cancellationToken);
        var totalPages = totalItems == 0
            ? 0
            : (int)Math.Ceiling((double)totalItems / pageSize);
        return new CatalogPageResponse<SupplierResponse>(
            items.Select(ToResponse).ToArray(),
            page,
            pageSize,
            totalItems,
            totalPages);
    }

    public async Task<SupplierResponse?> GetByIdAsync(
        Guid id,
        CancellationToken cancellationToken)
    {
        var supplier = await repository.GetSupplierByIdAsync(id, cancellationToken);
        return supplier is null ? null : ToResponse(supplier);
    }

    public async Task<CatalogResult<SupplierResponse>> CreateAsync(
        SupplierCreateRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (!IsValid(request.Name, request.ContactName, request.PhoneNumber,
            request.Email, request.Address))
        {
            return CatalogResult<SupplierResponse>.Failure(CatalogError.InvalidSupplier);
        }

        if (await repository.SupplierNameExistsAsync(
            request.Name,
            exceptSupplierId: null,
            cancellationToken))
        {
            return CatalogResult<SupplierResponse>.Failure(CatalogError.DuplicateName);
        }

        var supplier = new Supplier
        {
            SupplierId = Guid.NewGuid(),
            Name = request.Name,
            ContactName = request.ContactName,
            PhoneNumber = request.PhoneNumber,
            Email = request.Email,
            Address = request.Address,
            IsActive = true
        };
        repository.Add(supplier);
        try
        {
            await repository.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException exception)
            when (SqlServerUniqueConstraintErrors.IsUniqueViolation(exception))
        {
            return CatalogResult<SupplierResponse>.Failure(CatalogError.DuplicateName);
        }

        return CatalogResult<SupplierResponse>.Success(ToResponse(supplier));
    }

    public async Task<CatalogResult<SupplierResponse>> UpdateAsync(
        Guid id,
        SupplierUpdateRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (!IsValid(request.Name, request.ContactName, request.PhoneNumber,
            request.Email, request.Address))
        {
            return CatalogResult<SupplierResponse>.Failure(CatalogError.InvalidSupplier);
        }

        var supplier = await repository.GetSupplierByIdAsync(id, cancellationToken);
        if (supplier is null)
        {
            return CatalogResult<SupplierResponse>.Failure(CatalogError.NotFound);
        }

        if (!string.Equals(supplier.Name, request.Name, StringComparison.Ordinal)
            && await repository.SupplierNameExistsAsync(
                request.Name,
                exceptSupplierId: id,
                cancellationToken))
        {
            return CatalogResult<SupplierResponse>.Failure(CatalogError.DuplicateName);
        }

        supplier.Name = request.Name;
        supplier.ContactName = request.ContactName;
        supplier.PhoneNumber = request.PhoneNumber;
        supplier.Email = request.Email;
        supplier.Address = request.Address;
        try
        {
            await repository.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException exception)
            when (SqlServerUniqueConstraintErrors.IsUniqueViolation(exception))
        {
            return CatalogResult<SupplierResponse>.Failure(CatalogError.DuplicateName);
        }

        return CatalogResult<SupplierResponse>.Success(ToResponse(supplier));
    }

    public async Task<CatalogResult<SupplierResponse>> SetActiveAsync(
        Guid id,
        bool isActive,
        CancellationToken cancellationToken)
    {
        var supplier = await repository.GetSupplierByIdAsync(id, cancellationToken);
        if (supplier is null)
        {
            return CatalogResult<SupplierResponse>.Failure(CatalogError.NotFound);
        }

        supplier.IsActive = isActive;
        await repository.SaveChangesAsync(cancellationToken);
        return CatalogResult<SupplierResponse>.Success(ToResponse(supplier));
    }

    private static bool IsValid(
        string name,
        string? contactName,
        string? phoneNumber,
        string? email,
        string? address)
    {
        return !string.IsNullOrWhiteSpace(name)
            && name.Length <= 150
            && (contactName is null || contactName.Length <= 150)
            && (phoneNumber is null || phoneNumber.Length <= 20)
            && (email is null || email.Length <= 254 && EmailValidator.IsValid(email))
            && (address is null || address.Length <= 300);
    }

    private static int GetSkip(int page, int pageSize)
    {
        return (int)Math.Min((long)(page - 1) * pageSize, int.MaxValue);
    }

    private static SupplierResponse ToResponse(Supplier supplier)
    {
        return new SupplierResponse(
            supplier.SupplierId,
            supplier.Name,
            supplier.ContactName,
            supplier.PhoneNumber,
            supplier.Email,
            supplier.Address,
            supplier.IsActive);
    }
}
