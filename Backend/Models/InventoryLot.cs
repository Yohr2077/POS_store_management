namespace Backend.Models;

public sealed class InventoryLot
{
    public Guid LotId { get; set; }

    public Guid ProductId { get; set; }

    public Guid SupplierId { get; set; }

    public string LotCode { get; set; } = null!;

    public DateOnly? ExpiryDate { get; set; }

    public DateTime CreatedAt { get; set; }

    public Product Product { get; set; } = null!;

    public Supplier Supplier { get; set; } = null!;

    public ICollection<ReceivingLine> ReceivingLines { get; set; } = new List<ReceivingLine>();

    public ICollection<Inventory> Inventories { get; set; } = new List<Inventory>();

    public ICollection<StockMovement> StockMovements { get; set; } = new List<StockMovement>();
}
