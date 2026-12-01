using System.ComponentModel.DataAnnotations;

namespace Backend.DTOs.Receivings;

/// <summary>Allocations used to create a draft receiving.</summary>
public sealed record CreateReceivingRequest
{
    [Required, MaxLength(200)]
    public required IReadOnlyList<ReceivingLineRequest> Lines { get; init; }
}
