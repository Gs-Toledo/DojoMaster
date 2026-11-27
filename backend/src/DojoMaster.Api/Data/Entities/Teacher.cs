namespace DojoMaster.Api.Data.Entities;

public sealed class Teacher
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid AcademyId { get; set; }
    public Guid UserId { get; set; }
    public string FullName { get; set; } = string.Empty;
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;

    public Academy? Academy { get; set; }
    public User? User { get; set; }
    public ICollection<TeacherModality> TeacherModalities { get; set; } = new List<TeacherModality>();
}
