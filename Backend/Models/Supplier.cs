namespace Backend.Models;

public sealed class Supplier
{
    public Guid SupplierId { get; set; }

    public string Name { get; set; } = null!;

    public string? ContactName { get; set; }

    public string? PhoneNumber { get; set; }

    public string? Email { get; set; }

    public string? Address { get; set; }

    public bool IsActive { get; set; } = true;

    public ICollection<InventoryLot> InventoryLots { get; set; } = new List<InventoryLot>();
}
