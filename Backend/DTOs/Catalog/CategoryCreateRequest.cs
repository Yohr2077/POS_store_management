using System.ComponentModel.DataAnnotations;

namespace Backend.DTOs.Catalog;

/// <summary>Payload for creating a product category.</summary>
public sealed record CategoryCreateRequest
{
    [Required, StringLength(100)]
    public required string Name { get; init; }

    [StringLength(500)]
    public string? Description { get; init; }
}
