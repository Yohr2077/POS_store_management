namespace Backend.Models;

public sealed class PurchaseOrderLine
{
    public Guid PurchaseLineId { get; set; }

    public Guid PurchaseId { get; set; }

    public Guid ProductId { get; set; }

    public string ProductNameSnapshot { get; set; } = null!;

    public string SkuSnapshot { get; set; } = null!;

    public decimal OrderedQuantity { get; set; }

    public decimal UnitCost { get; set; }

    public decimal LineTotal { get; set; }

    public PurchaseOrder PurchaseOrder { get; set; } = null!;

    public Product Product { get; set; } = null!;

    public ICollection<ReceivingLine> ReceivingLines { get; set; } = new List<ReceivingLine>();
}
