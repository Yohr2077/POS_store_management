namespace Backend.DTOs.Catalog;

/// <summary>Payload for enabling or ending cooperation with a supplier.</summary>
public sealed record SupplierStatusRequest
{
    public required bool IsActive { get; init; }
}
