namespace DojoMaster.Services.DTOs;

public sealed record TeacherDto(
    Guid Id,
    Guid UserId,
    string FullName,
    string Email,
    string? PhoneWhatsapp,
    bool IsActive,
    IReadOnlyList<ModalityDto> Modalities);

public sealed record CreateTeacherRequest(
    string FullName,
    string Email,
    string? Cpf,
    string? PhoneWhatsapp,
    string Password,
    IReadOnlyList<Guid> ModalityIds);

public sealed record UpdateTeacherRequest(
    string FullName,
    bool IsActive,
    string? PhoneWhatsapp,
    IReadOnlyList<Guid> ModalityIds);
