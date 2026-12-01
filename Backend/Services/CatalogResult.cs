namespace Backend.Services;

public enum CatalogError
{
    None,
    NotFound,
    InvalidName,
    DuplicateName,
    InvalidSku,
    InvalidUnitName,
    DuplicateSku,
    DuplicateBarcode,
    Conflict,
    InvalidPrice,
    InvalidCategory,
    InactiveCategory,
    InvalidSupplier,
    CategoryExpiryConflict,
    ProductExpiryConflict,
    ProductCategoryChanged
}

public sealed record CatalogResult<T>(T? Value, CatalogError Error)
{
    public static CatalogResult<T> Success(T value) => new(value, CatalogError.None);

    public static CatalogResult<T> Failure(CatalogError error) => new(default, error);
}
