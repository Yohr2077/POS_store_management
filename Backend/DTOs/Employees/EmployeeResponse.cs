namespace Backend.DTOs.Employees;

/// <summary>
/// Employee profile returned by the employee management API (MANAGER).
/// HasAccount only says whether a login account is linked; no account data (UserId, Email,
/// RoleCode or credentials) is exposed here.
/// </summary>
public sealed record EmployeeResponse(
    Guid EmployeeId,
    string? FullName,
    string? PhoneNumber,
    bool IsActive,
    bool HasAccount);
