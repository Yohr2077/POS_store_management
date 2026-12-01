using System.ComponentModel.DataAnnotations;

namespace Backend.DTOs.Sales;

/// <summary>
/// POS checkout payload. Only products, quantities and the payment method are accepted;
/// prices, totals and the employee are always determined by the backend.
/// </summary>
public sealed record CheckoutRequest
{
    [Required, MinLength(1), MaxLength(200)]
    public required IReadOnlyList<CheckoutLineRequest> Lines { get; init; }

    /// <summary>CASH or QR (QR is confirmed manually by the cashier).</summary>
    [Required, StringLength(20)]
    public required string PaymentMethod { get; init; }
}

/// <summary>One product in the cart. Each ProductId may appear only once.</summary>
public sealed record CheckoutLineRequest
{
    [Required]
    public required Guid ProductId { get; init; }

    [Range(typeof(decimal), "0.001", "999999999999999.999")]
    public required decimal Quantity { get; init; }
}
