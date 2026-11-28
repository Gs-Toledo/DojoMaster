using DojoMaster.Domain.Enums;

namespace DojoMaster.Domain.Entities;

public sealed class NotificationLog
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid AcademyId { get; set; }
    public Guid InvoiceId { get; set; }
    public string RecipientPhone { get; set; } = string.Empty;
    public NotificationTriggerType TriggerType { get; set; }
    public string? ExternalMessageId { get; set; }
    public NotificationStatus Status { get; set; } = NotificationStatus.Queued;
    public string? ErrorMessage { get; set; }
    public DateTime SentAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime? UpdatedAtUtc { get; set; }

    public Academy? Academy { get; set; }
    public Invoice? Invoice { get; set; }
}
