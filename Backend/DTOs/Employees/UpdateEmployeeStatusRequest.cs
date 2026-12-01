namespace Backend.DTOs.Employees;

/// <summary>Payload for enabling or disabling an employee and its account.</summary>
public sealed record UpdateEmployeeStatusRequest
{
    public required bool IsActive { get; init; }
}
