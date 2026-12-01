namespace Backend.DTOs.Common;

/// <summary>A page of results with paging metadata.</summary>
public sealed record PageResponse<T>(
    IReadOnlyList<T> Items,
    int Page,
    int PageSize,
    int TotalItems,
    int TotalPages);
