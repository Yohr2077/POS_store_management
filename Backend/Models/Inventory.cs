namespace Backend.Models;

public sealed class Inventory
{
    public Guid InventoryId { get; set; }

    public Guid ProductId { get; set; }

    public Guid? LotId { get; set; }

    public decimal QuantityOnHand { get; set; }

    public DateTime UpdatedAt { get; set; }

    public Guid Version { get; set; } = Guid.NewGuid();

    public Product Product { get; set; } = null!;

    public InventoryLot? InventoryLot { get; set; }
}
