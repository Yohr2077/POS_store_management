using System.ComponentModel.DataAnnotations;

namespace Backend.DTOs.Employees;

/// <summary>
/// Payload for creating an employee profile (MANAGER). No login account is created here;
/// an ADMIN creates the account later with POST /api/v1/accounts.
/// </summary>
public sealed record CreateEmployeeRequest
{
    [Required, StringLength(150)]
    public required string FullName { get; init; }

    [StringLength(20)]
    public string? PhoneNumber { get; init; }
}
