using DojoMaster.Domain.Enums;

namespace DojoMaster.Domain.Entities;

public sealed class Invoice
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid AcademyId { get; set; }
    public Guid? SubscriptionId { get; set; }
    public Guid StudentId { get; set; }
    public string? ExternalChargeId { get; set; }
    public string? Description { get; set; }
    public int AmountCents { get; set; }
    public int? PaidAmountCents { get; set; }
    public DateOnly DueDate { get; set; }
    public InvoiceStatus Status { get; set; } = InvoiceStatus.Pending;
    public string? BoletoUrl { get; set; }
    public string? BoletoBarcode { get; set; }
    public string? PixCopyPaste { get; set; }
    public DateTime? PaidAtUtc { get; set; }
    public string? ManualPaymentMethod { get; set; }
    public string? CanceledReason { get; set; }
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;

    public Academy? Academy { get; set; }
    public Student? Student { get; set; }
    public Subscription? Subscription { get; set; }
}
