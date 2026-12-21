namespace DojoMaster.Domain.Entities;

public sealed class PaymentConfigAuditLog
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid AcademyId { get; set; }
    public Guid ChangedByUserId { get; set; }
    public string Action { get; set; } = string.Empty;
    public string? PreviousAccountSummary { get; set; }
    public string? NewAccountSummary { get; set; }
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;

    public Academy? Academy { get; set; }
}
