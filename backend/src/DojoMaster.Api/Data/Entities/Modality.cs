namespace DojoMaster.Api.Data.Entities;

public static class ModalityCatalog
{
    public static readonly IReadOnlyList<string> Defaults =
    [
        "Jiu-Jitsu",
        "Muay Thai",
        "Capoeira",
        "Kickboxing",
        "Boxe",
        "Crossfight",
        "Judô",
        "Karatê",
        "Taekwondo",
        "Funcional",
        "Defesa Pessoal"
    ];
}

public sealed class Modality
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid AcademyId { get; set; }
    public string Name { get; set; } = string.Empty;
    public bool IsActive { get; set; } = true;

    public Academy? Academy { get; set; }
    public ICollection<TeacherModality> TeacherModalities { get; set; } = new List<TeacherModality>();
}
