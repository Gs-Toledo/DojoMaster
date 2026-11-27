namespace DojoMaster.Api.Data.Entities;

public enum LgpdAuditAction
{
    ConsentGranted,
    ExportRequested,
    DeletionRequested,
    HealthDataPurged,
    PiiAnonymized,
    RetentionAutoPurge
}

public sealed class LgpdAuditLog
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid AcademyId { get; set; }
    public Guid SubjectStudentId { get; set; }
    public LgpdAuditAction Action { get; set; }
    public string PerformedByRole { get; set; } = string.Empty;
    public DateTime ExecutedAtUtc { get; set; } = DateTime.UtcNow;

    public Academy? Academy { get; set; }
}
