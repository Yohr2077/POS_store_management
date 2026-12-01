namespace Backend.Models;

/// <summary>
/// Sales order statuses. MVP checkout creates the order and its full payment in one
/// transaction, so the only stored status is COMPLETED.
/// </summary>
public static class SalesOrderStatuses
{
    public const string Completed = "COMPLETED";
}

public static class PaymentMethods
{
    public const string Cash = "CASH";
    public const string Qr = "QR";
}

/// <summary>
/// Direction of a stock movement. QuantityChange is always positive; RECEIPT increases
/// on-hand stock and SALE decreases it.
/// </summary>
public static class StockMovementTypes
{
    public const string Receipt = "RECEIPT";
    public const string Sale = "SALE";
}
