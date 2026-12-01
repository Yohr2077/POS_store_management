namespace Backend.Models;

/// <summary>
/// FEFO allocation of a sales line to one inventory lot. The checkout service guarantees
/// that the allocations of a line sum to the line quantity and that the lot belongs to the
/// line's product.
/// </summary>
public sealed class SalesOrderLineLot
{
    public Guid SalesOrderLineLotId { get; set; }

    public Guid SalesOrderLineId { get; set; }

    public Guid LotId { get; set; }

    public decimal Quantity { get; set; }

    public SalesOrderLine SalesOrderLine { get; set; } = null!;

    public InventoryLot InventoryLot { get; set; } = null!;
}
