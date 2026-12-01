namespace Backend.Models;

/// <summary>
/// A POS sale. Created and completed atomically at checkout together with its single
/// <see cref="Payment"/>; MVP has no discount, tax or fee, so TotalAmount equals Subtotal.
/// </summary>
public sealed class SalesOrder
{
    public Guid SalesOrderId { get; set; }

    public string OrderCode { get; set; } = null!;

    /// <summary>Employee who performed the sale.</summary>
    public Guid EmployeeId { get; set; }

    /// <summary>UTC.</summary>
    public DateTime CreatedAt { get; set; }

    public decimal Subtotal { get; set; }

    public decimal TotalAmount { get; set; }

    public string Status { get; set; } = SalesOrderStatuses.Completed;

    public ICollection<SalesOrderLine> Lines { get; set; } = new List<SalesOrderLine>();

    public Payment? Payment { get; set; }
}
