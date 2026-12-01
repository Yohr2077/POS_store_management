namespace Backend.DTOs.Catalog;

/// <summary>Supplier profile and its current cooperation status.</summary>
public sealed record SupplierResponse(
    Guid SupplierId,
    string Name,
    string? ContactName,
    string? PhoneNumber,
    string? Email,
    string? Address,
    bool IsActive);
