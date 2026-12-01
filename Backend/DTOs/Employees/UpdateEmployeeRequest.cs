using System.ComponentModel.DataAnnotations;

namespace Backend.DTOs.Employees;

/// <summary>Payload for updating an employee's profile fields.</summary>
public sealed record UpdateEmployeeRequest
{
    [Required, StringLength(150)]
    public required string FullName { get; init; }

    [StringLength(20)]
    public string? PhoneNumber { get; init; }
}
