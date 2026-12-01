namespace Backend.Models;

public sealed class ReceivingLine
{
    public Guid ReceivingLineId { get; set; }

    public Guid ReceivingId { get; set; }

    public Guid PurchaseLineId { get; set; }

    public Guid? LotId { get; set; }

    public decimal ReceivedQuantity { get; set; }

    public Receiving Receiving { get; set; } = null!;

    public PurchaseOrderLine PurchaseOrderLine { get; set; } = null!;

    public InventoryLot? InventoryLot { get; set; }
}
