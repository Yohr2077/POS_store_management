namespace Backend.Services;

public enum SalesError
{
    None,
    /// <summary>400: malformed cart, quantity, duplicate product or payment method.</summary>
    InvalidRequest,
    /// <summary>403: the account is inactive or not linked to an active Employee.</summary>
    InvalidActor,
    /// <summary>404: a product in the cart does not exist.</summary>
    ProductNotFound,
    /// <summary>404: the sales order does not exist or is not visible to the caller.</summary>
    NotFound,
    /// <summary>409: a product in the cart is inactive.</summary>
    ProductInactive,
    /// <summary>409: a stored selling price is outside the valid range.</summary>
    InvalidProductPrice,
    /// <summary>409: the order total is zero (a payment must be positive) or too large.</summary>
    InvalidTotal,
    /// <summary>409: sellable (non-expired) stock is lower than the requested quantity.</summary>
    InsufficientStock,
    /// <summary>409: concurrent change detected (category, inventory version, unique key).</summary>
    Conflict
}

/// <summary>Outcome of a sales operation. ProductId identifies the failing cart line when known.</summary>
public sealed record SalesResult<T>(T? Value, SalesError Error, Guid? ProductId = null)
{
    public static SalesResult<T> Success(T value) => new(value, SalesError.None);

    public static SalesResult<T> Failure(SalesError error, Guid? productId = null) =>
        new(default, error, productId);
}
