namespace Backend.Models;

public sealed class PurchaseOrder
{
    public Guid PurchaseId { get; set; }

    public Guid SupplierId { get; set; }

    public string SupplierNameSnapshot { get; set; } = null!;

    public string Status { get; set; } = PurchaseStatuses.Draft;

    public decimal TotalAmount { get; set; }

    public Guid CreatedBy { get; set; }

    public DateTime CreatedAt { get; set; }

    public Guid Version { get; set; } = Guid.NewGuid();

    public Supplier Supplier { get; set; } = null!;

    public ICollection<PurchaseOrderLine> Lines { get; set; } = new List<PurchaseOrderLine>();

    public ICollection<Receiving> Receivings { get; set; } = new List<Receiving>();
}
