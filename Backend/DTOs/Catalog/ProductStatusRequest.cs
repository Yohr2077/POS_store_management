namespace Backend.DTOs.Catalog;

/// <summary>Payload for enabling or discontinuing a product.</summary>
public sealed record ProductStatusRequest
{
    public required bool IsActive { get; init; }
}
