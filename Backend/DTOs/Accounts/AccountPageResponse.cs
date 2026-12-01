namespace Backend.DTOs.Accounts;

/// <summary>A page of login accounts for the account management API (ADMIN).</summary>
public sealed record AccountPageResponse(
    IReadOnlyList<AccountResponse> Items,
    int Page,
    int PageSize,
    int TotalItems,
    int TotalPages);
