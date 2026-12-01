namespace Backend.Models;

public sealed class Product
{
    public Guid ProductId { get; set; }

    public Guid CategoryId { get; set; }

    public string Sku { get; set; } = null!;

    public string? Barcode { get; set; }

    public string Name { get; set; } = null!;

    public string? Description { get; set; }

    public decimal SellingPrice { get; set; }

    public string UnitName { get; set; } = null!;

    public bool IsActive { get; set; } = true;

    public Category Category { get; set; } = null!;

    public ICollection<InventoryLot> InventoryLots { get; set; } = new List<InventoryLot>();
}
