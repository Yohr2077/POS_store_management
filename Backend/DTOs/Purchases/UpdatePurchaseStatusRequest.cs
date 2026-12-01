using System.ComponentModel.DataAnnotations;

namespace Backend.DTOs.Purchases;

/// <summary>Payload for cancelling a draft purchase.</summary>
public sealed record UpdatePurchaseStatusRequest
{
    [Required, StringLength(20)]
    public required string Status { get; init; }
}
