namespace Backend.DTOs.Accounts;

/// <summary>Non-sensitive account details linked to an employee.</summary>
public sealed record AccountResponse(
    Guid UserId,
    Guid EmployeeId,
    string? FullName,
    string Email,
    string RoleCode,
    bool IsActive);
