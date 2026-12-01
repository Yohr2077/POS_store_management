namespace Backend.Models;

public sealed class Category
{
    public Guid CategoryId { get; set; }

    public string Name { get; set; } = null!;

    public string? Description { get; set; }

    public bool IsActive { get; set; } = true;

    public bool RequiresExpiryDate { get; set; }

    public ICollection<Product> Products { get; set; } = new List<Product>();
}
