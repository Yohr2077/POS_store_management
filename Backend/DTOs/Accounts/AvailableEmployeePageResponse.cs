namespace Backend.DTOs.Accounts;

/// <summary>A page of active employees without a login account (ADMIN account creation).</summary>
public sealed record AvailableEmployeePageResponse(
    IReadOnlyList<AvailableEmployeeResponse> Items,
    int Page,
    int PageSize,
    int TotalItems,
    int TotalPages);
