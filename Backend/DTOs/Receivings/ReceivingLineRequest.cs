using System.ComponentModel.DataAnnotations;

namespace Backend.DTOs.Receivings;

/// <summary>A received quantity allocated to a purchase line and inventory lot.</summary>
public sealed record ReceivingLineRequest
{
    [Required]
    public required Guid PurchaseLineId { get; init; }

    [Range(typeof(decimal), "0", "999999999999999.999")]
    public required decimal ActualReceivedQuantity { get; init; }

    [Required, StringLength(100)]
    public required string LotCode { get; init; }

    public DateOnly? ExpiryDate { get; init; }
}
