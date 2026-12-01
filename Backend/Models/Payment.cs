namespace Backend.Models;

/// <summary>
/// The single payment of a sales order (CASH or manually confirmed QR). There is no
/// credit sale and no external payment-gateway data.
/// </summary>
public sealed class Payment
{
    public Guid PaymentId { get; set; }

    public Guid SalesOrderId { get; set; }

    public string PaymentMethod { get; set; } = null!;

    public decimal Amount { get; set; }

    /// <summary>UTC.</summary>
    public DateTime PaidAt { get; set; }

    /// <summary>Employee who confirmed the payment (for QR, the manual confirmation).</summary>
    public Guid ConfirmedByEmployeeId { get; set; }

    public SalesOrder SalesOrder { get; set; } = null!;
}
