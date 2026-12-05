using DojoMaster.Domain.Enums;

namespace DojoMaster.Domain.Entities;

public sealed class Subscription
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid AcademyId { get; set; }
    public Guid StudentId { get; set; }
    public Guid PlanId { get; set; }
    public PaymentMethodPreference PaymentMethod { get; set; } = PaymentMethodPreference.Pix;
    public string? ExternalSubscriptionId { get; set; }
    public int AmountCents { get; set; }
    public int DiscountCents { get; set; }
    public int DueDay { get; set; } = 10;
    public decimal FinePercent { get; set; } = 2.0m;
    public decimal InterestPercentMonth { get; set; } = 1.0m;
    public SubscriptionStatus Status { get; set; } = SubscriptionStatus.Active;
    public DateTime? CanceledAtUtc { get; set; }
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;

    public Academy? Academy { get; set; }
    public Student? Student { get; set; }
    public Plan? Plan { get; set; }
    public ICollection<Invoice> Invoices { get; set; } = new List<Invoice>();
}
