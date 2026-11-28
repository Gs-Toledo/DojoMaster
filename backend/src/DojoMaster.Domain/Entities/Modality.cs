namespace DojoMaster.Domain.Entities;

public sealed class Modality
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid AcademyId { get; set; }
    public string Name { get; set; } = string.Empty;
    public bool IsActive { get; set; } = true;

    public Academy? Academy { get; set; }
    public ICollection<TeacherModality> TeacherModalities { get; set; } = new List<TeacherModality>();
}
