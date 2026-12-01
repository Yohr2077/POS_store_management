using System.ComponentModel.DataAnnotations;

namespace Backend.DTOs.Catalog;

/// <summary>Payload for updating product details and category assignment.</summary>
public sealed record ProductUpdateRequest
{
    [Required, StringLength(50)]
    public required string Sku { get; init; }

    [StringLength(100)]
    public string? Barcode { get; init; }

    [Required, StringLength(200)]
    public required string Name { get; init; }

    [StringLength(500)]
    public string? Description { get; init; }

    [Required]
    public required string UnitName { get; init; }

    public required Guid CategoryId { get; init; }

    [Range(typeof(decimal), "0", "9999999999999999.99")]
    public required decimal SellingPrice { get; init; }
}
