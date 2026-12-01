using System.ComponentModel.DataAnnotations;

namespace Backend.DTOs.Catalog;

/// <summary>Payload for updating supplier contact details.</summary>
public sealed record SupplierUpdateRequest
{
    [Required, StringLength(150)]
    public required string Name { get; init; }

    [StringLength(150)]
    public string? ContactName { get; init; }

    [StringLength(20)]
    public string? PhoneNumber { get; init; }

    [EmailAddress, StringLength(254)]
    public string? Email { get; init; }

    [StringLength(300)]
    public string? Address { get; init; }
}
