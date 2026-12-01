using System.ComponentModel.DataAnnotations;

namespace Backend.DTOs.Accounts;

/// <summary>Payload for changing an account's canonical login email.</summary>
public sealed record UpdateAccountEmailRequest
{
    [Required]
    public required string Email { get; init; }
}
