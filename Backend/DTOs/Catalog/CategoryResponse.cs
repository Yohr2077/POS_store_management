namespace Backend.DTOs.Catalog;

/// <summary>Category details returned by the management API.</summary>
public sealed record CategoryResponse(
    Guid CategoryId,
    string Name,
    string? Description,
    bool RequiresExpiryDate,
    bool IsActive);
