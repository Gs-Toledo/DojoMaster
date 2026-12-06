using DojoMaster.Domain.Enums;

namespace DojoMaster.Domain.Entities;

public sealed class BillingNotificationRule
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid AcademyId { get; set; }
    public NotificationTriggerType TriggerType { get; set; }
    public int DaysOffset { get; set; }
    public string TemplateName { get; set; } = string.Empty;
    public string? MessageTemplate { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;

    public Academy? Academy { get; set; }
}
