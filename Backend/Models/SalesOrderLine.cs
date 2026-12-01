namespace Backend.Models;

/// <summary>
/// One product in a sale. Sku, ProductName, UnitName and UnitPrice are snapshots taken at
/// checkout and are never recalculated from the current Product.
/// </summary>
public sealed class SalesOrderLine
{
    public Guid SalesOrderLineId { get; set; }

    public Guid SalesOrderId { get; set; }

    public Guid ProductId { get; set; }

    public string SkuSnapshot { get; set; } = null!;

    public string ProductNameSnapshot { get; set; } = null!;

    public string UnitNameSnapshot { get; set; } = null!;

    public decimal Quantity { get; set; }

    public decimal UnitPrice { get; set; }

    public decimal LineTotal { get; set; }

    public SalesOrder SalesOrder { get; set; } = null!;

    public Product Product { get; set; } = null!;

    public ICollection<SalesOrderLineLot> LotAllocations { get; set; } =
        new List<SalesOrderLineLot>();
}
