namespace Backend.Models;

public sealed class Receiving
{
    public Guid ReceivingId { get; set; }

    public Guid PurchaseId { get; set; }

    public string Status { get; set; } = ReceivingStatuses.Draft;

    public Guid CreatedBy { get; set; }

    public DateTime CreatedAt { get; set; }

    public Guid? ConfirmedBy { get; set; }

    public DateTime? ConfirmedAt { get; set; }

    public Guid Version { get; set; } = Guid.NewGuid();

    public PurchaseOrder PurchaseOrder { get; set; } = null!;

    public ICollection<ReceivingLine> Lines { get; set; } = new List<ReceivingLine>();
}
