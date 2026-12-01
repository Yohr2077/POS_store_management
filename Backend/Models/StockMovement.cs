namespace Backend.Models;

/// <summary>
/// An immutable stock change for one product lot. QuantityChange is always positive;
/// <see cref="MovementType"/> gives the direction. A RECEIPT references exactly one
/// Receiving and a SALE exactly one SalesOrder (enforced by a CHECK constraint).
/// </summary>
public sealed class StockMovement
{
    public Guid StockMovementId { get; set; }

    public Guid ProductId { get; set; }

    public string MovementType { get; set; } = null!;

    public Guid? ReceivingId { get; set; }

    public Guid? SalesOrderId { get; set; }

    public Guid? LotId { get; set; }

    public decimal QuantityChange { get; set; }

    public Guid CreatedBy { get; set; }

    public DateTime CreatedAt { get; set; }

    public Product Product { get; set; } = null!;

    public Receiving? Receiving { get; set; }

    public SalesOrder? SalesOrder { get; set; }

    public InventoryLot? InventoryLot { get; set; }
}
