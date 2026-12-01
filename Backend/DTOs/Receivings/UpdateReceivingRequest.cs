using System.ComponentModel.DataAnnotations;

namespace Backend.DTOs.Receivings;

/// <summary>Payload for replacing allocations on a draft receiving.</summary>
public sealed record UpdateReceivingRequest
{
    [Required, MaxLength(200)]
    public required IReadOnlyList<ReceivingLineRequest> Lines { get; init; }
}
