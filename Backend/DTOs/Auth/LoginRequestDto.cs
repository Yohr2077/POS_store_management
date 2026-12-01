using System.ComponentModel.DataAnnotations;

namespace Backend.DTOs.Auth;

public sealed class LoginRequestDto
{
    [Required]
    [EmailAddress]
    [StringLength(254)]
    public required string Email { get; init; }

    [Required]
    public required string Password { get; init; }
}
