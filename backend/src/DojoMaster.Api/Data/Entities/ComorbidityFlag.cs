namespace DojoMaster.Api.Data.Entities;

public enum ComorbiditySeverity
{
    Info,
    Attention,
    Critical
}

public sealed class ComorbidityFlag
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid AcademyId { get; set; }
    public Guid StudentId { get; set; }
    public Guid CreatedByUserId { get; set; }

    public string Title { get; set; } = string.Empty;
    public string? Description { get; set; }
    public ComorbiditySeverity Severity { get; set; } = ComorbiditySeverity.Info;
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;

    public Academy? Academy { get; set; }
    public Student? Student { get; set; }
    public User? CreatedByUser { get; set; }
}
