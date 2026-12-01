namespace Backend.DTOs.Catalog;

/// <summary>A page of catalog records and their paging metadata.</summary>
public sealed record CatalogPageResponse<T>(
    IReadOnlyList<T> Items,
    int Page,
    int PageSize,
    int TotalItems,
    int TotalPages);
