namespace DojoMaster.Api.Data.Entities;

public sealed class ParqForm
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid AcademyId { get; set; }
    public Guid StudentId { get; set; }

    public bool Q1HeartBp { get; set; }
    public bool Q2ChestPain { get; set; }
    public bool Q3Dizziness { get; set; }
    public bool Q4BoneJoint { get; set; }
    public bool Q5ContinuousMedication { get; set; }
    public bool Q6HeartBpTreatment { get; set; }
    public bool Q7SurgeryOrTreatment { get; set; }
    public bool Q8OtherReason { get; set; }

    public bool HasPositiveAnswer { get; set; }
    public string? Location { get; set; }
    public DateTime SignedAtUtc { get; set; } = DateTime.UtcNow;

    public Academy? Academy { get; set; }
    public Student? Student { get; set; }
}
