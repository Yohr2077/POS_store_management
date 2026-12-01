namespace Backend.DTOs.Accounts;

/// <summary>
/// An active employee without a login account, offered to ADMIN only to pick the employee of a new
/// account. Deliberately limited to the fields needed for that choice.
/// </summary>
public sealed record AvailableEmployeeResponse(
    Guid EmployeeId,
    string? FullName,
    string? PhoneNumber);
