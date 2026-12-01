using System.ComponentModel.DataAnnotations;

namespace Backend.DTOs.Purchases;

/// <summary>Payload for replacing the editable details of a draft purchase.</summary>
public sealed record UpdatePurchaseRequest
{
    [Required]
    public required Guid SupplierId { get; init; }

    [Required, MinLength(1), MaxLength(200)]
    public required IReadOnlyList<PurchaseLineRequest> Lines { get; init; }
}
