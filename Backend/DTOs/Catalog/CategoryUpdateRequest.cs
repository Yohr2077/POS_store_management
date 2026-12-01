using System.ComponentModel.DataAnnotations;

namespace Backend.DTOs.Catalog;

/// <summary>Payload for updating a product category.</summary>
public sealed record CategoryUpdateRequest
{
    [Required, StringLength(100)]
    public required string Name { get; init; }

    [StringLength(500)]
    public string? Description { get; init; }

    public required bool RequiresExpiryDate { get; init; }
}
