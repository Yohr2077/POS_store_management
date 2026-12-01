using System.ComponentModel.DataAnnotations;

namespace Backend.DTOs.Accounts;

/// <summary>
/// Payload for creating a login account (ADMIN) for an existing, active Employee that has no
/// account yet. An account can never be created without an Employee.
/// </summary>
public sealed record CreateAccountRequest
{
    [Required]
    public required Guid EmployeeId { get; init; }

    [Required]
    public required string Email { get; init; }

    [Required]
    public required string Password { get; init; }

    [Required]
    public required string RoleCode { get; init; }
}
