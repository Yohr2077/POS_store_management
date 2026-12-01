namespace Backend.DTOs.Catalog;

/// <summary>Payload for enabling or disabling a category.</summary>
public sealed record CategoryStatusRequest
{
    public required bool IsActive { get; init; }
}
