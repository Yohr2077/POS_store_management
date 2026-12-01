namespace Backend.DTOs.Catalog;

/// <summary>Product details with its category and current selling price.</summary>
public sealed record ProductResponse(
    Guid ProductId,
    string Sku,
    string? Barcode,
    string Name,
    string? Description,
    Guid CategoryId,
    string CategoryName,
    decimal SellingPrice,
    string? UnitName,
    bool IsActive);
