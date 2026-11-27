namespace DojoMaster.Api.Data.Entities;

public sealed class TeacherModality
{
    public Guid TeacherId { get; set; }
    public Guid ModalityId { get; set; }

    public Teacher? Teacher { get; set; }
    public Modality? Modality { get; set; }
}
