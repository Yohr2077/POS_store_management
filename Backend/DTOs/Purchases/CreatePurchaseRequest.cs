using System.ComponentModel.DataAnnotations;

namespace Backend.DTOs.Purchases;

/// <summary>Payload for creating a draft purchase order.</summary>
public sealed record CreatePurchaseRequest
{
    [Required]
    public required Guid SupplierId { get; init; }

    [Required, MinLength(1), MaxLength(200)]
    public required IReadOnlyList<PurchaseLineRequest> Lines { get; init; }
}
