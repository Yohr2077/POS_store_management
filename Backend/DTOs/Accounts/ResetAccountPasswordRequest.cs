using System.ComponentModel.DataAnnotations;

namespace Backend.DTOs.Accounts;

/// <summary>Payload for resetting another employee's account password.</summary>
public sealed record ResetAccountPasswordRequest
{
    [Required]
    public required string Password { get; init; }
}
