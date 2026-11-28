namespace DojoMaster.Domain.Entities;

public sealed class StudentModality
{
    public Guid StudentId { get; set; }
    public Guid ModalityId { get; set; }

    public Student? Student { get; set; }
    public Modality? Modality { get; set; }
}
