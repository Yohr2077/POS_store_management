namespace Backend.DTOs.Employees;

/// <summary>A page of employee profiles and paging metadata.</summary>
public sealed record EmployeePageResponse(
    IReadOnlyList<EmployeeResponse> Items,
    int Page,
    int PageSize,
    int TotalItems,
    int TotalPages);
