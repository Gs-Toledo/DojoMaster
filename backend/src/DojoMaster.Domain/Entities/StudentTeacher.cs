namespace DojoMaster.Domain.Entities;

public sealed class StudentTeacher
{
    public Guid StudentId { get; set; }
    public Guid TeacherId { get; set; }

    public Student? Student { get; set; }
    public Teacher? Teacher { get; set; }
}
