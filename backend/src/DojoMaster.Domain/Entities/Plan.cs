using DojoMaster.Domain.Enums;

namespace DojoMaster.Domain.Entities;

public sealed class Plan
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid AcademyId { get; set; }
    public string Name { get; set; } = string.Empty;
    public PlanType PlanType { get; set; } = PlanType.Mensal;
    public int AmountCents { get; set; }
    public decimal FinePercent { get; set; } = 2.0m;
    public decimal InterestPercentMonth { get; set; } = 1.0m;
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;

    public Academy? Academy { get; set; }
}
