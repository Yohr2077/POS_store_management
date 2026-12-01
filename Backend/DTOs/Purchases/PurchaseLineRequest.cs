using System.ComponentModel.DataAnnotations;

namespace Backend.DTOs.Purchases;

/// <summary>A product and unit cost included in a purchase order.</summary>
public sealed record PurchaseLineRequest
{
    [Required]
    public required Guid ProductId { get; init; }

    [Range(typeof(decimal), "0.001", "999999999999999.999")]
    public required decimal OrderedQuantity { get; init; }

    [Range(typeof(decimal), "0", "9999999999999999.99")]
    public required decimal UnitCost { get; init; }
}
