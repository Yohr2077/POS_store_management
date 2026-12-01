namespace Backend.Services;

public enum PurchasingError
{
    None,
    NotFound,
    InvalidRequest,
    InactiveSupplier,
    InactiveProduct,
    Conflict,
    InvalidState,
    LotExpiryMismatch,
    ExpiryPolicyChanged,
    LotExpiryDatePassed,
    MissingLotAllocation,
    ZeroReceiptRequiresCancellation,
    ZeroReceiptHasPositiveQuantity
}

public sealed record PurchasingResult<T>(T? Value, PurchasingError Error)
{
    public static PurchasingResult<T> Success(T value) => new(value, PurchasingError.None);

    public static PurchasingResult<T> Failure(PurchasingError error) => new(default, error);
}
