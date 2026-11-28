using DojoMaster.Domain.Entities;
using DojoMaster.Domain.Enums;
using DojoMaster.Services.Abstractions;
using DojoMaster.Services.Abstractions.Repositories;
using DojoMaster.Services.Common;
using DojoMaster.Services.DTOs;

namespace DojoMaster.Services.Services;

public interface ITeacherService
{
    Task<ServiceResult<TeacherDto>> CreateTeacherAsync(
        CreateTeacherRequest request,
        CancellationToken ct = default);

    Task<ServiceResult<IReadOnlyList<TeacherDto>>> ListTeachersAsync(
        CancellationToken ct = default);

    Task<ServiceResult<TeacherDto>> UpdateTeacherAsync(
        Guid id,
        UpdateTeacherRequest request,
        CancellationToken ct = default);
}

public sealed class TeacherService(
    ITenantContext tenantContext,
    IUserRepository userRepository,
    ITeacherRepository teacherRepository,
    IModalityRepository modalityRepository,
    IUnitOfWork unitOfWork) : ITeacherService
{
    public async Task<ServiceResult<TeacherDto>> CreateTeacherAsync(
        CreateTeacherRequest request,
        CancellationToken ct = default)
    {
        if (tenantContext.AcademyId is not Guid academyId)
        {
            return ServiceResult<TeacherDto>.Forbidden();
        }

        var fullName = request.FullName?.Trim();
        var email = request.Email?.Trim().ToLowerInvariant();

        if (string.IsNullOrWhiteSpace(fullName)
            || string.IsNullOrWhiteSpace(email)
            || string.IsNullOrEmpty(request.Password))
        {
            return ServiceResult<TeacherDto>.BadRequest(
                "INVALID_REQUEST",
                "Nome completo, e-mail e senha são obrigatórios.");
        }

        var emailExists = await userRepository.ExistsByEmailAsync(academyId, email, ct);
        if (emailExists)
        {
            return ServiceResult<TeacherDto>.Conflict(
                "EMAIL_ALREADY_EXISTS",
                "Já existe um usuário cadastrado com este e-mail.");
        }

        string? normalizedCpf = null;
        if (!string.IsNullOrWhiteSpace(request.Cpf))
        {
            var digits = new string(request.Cpf.Where(char.IsDigit).ToArray());
            normalizedCpf = string.IsNullOrEmpty(digits) ? null : digits;

            if (normalizedCpf is not null)
            {
                var cpfExists = await userRepository.ExistsByCpfAsync(academyId, normalizedCpf, ct);
                if (cpfExists)
                {
                    return ServiceResult<TeacherDto>.Conflict(
                        "CPF_ALREADY_EXISTS",
                        "Já existe um usuário cadastrado com este CPF.");
                }
            }
        }

        var distinctModalityIds = (request.ModalityIds ?? [])
            .Distinct()
            .ToList();

        var modalities = distinctModalityIds.Count == 0
            ? new List<Modality>()
            : await modalityRepository.GetByIdsAsync(distinctModalityIds, ct);

        if (modalities.Count != distinctModalityIds.Count)
        {
            return ServiceResult<TeacherDto>.BadRequest(
                "INVALID_MODALITY",
                "Uma ou mais modalidades informadas são inválidas.");
        }

        var user = new User
        {
            AcademyId = academyId,
            FullName = fullName,
            Email = email,
            Cpf = normalizedCpf,
            PhoneWhatsapp = string.IsNullOrWhiteSpace(request.PhoneWhatsapp)
                ? null
                : request.PhoneWhatsapp.Trim(),
            PasswordHash = BCrypt.Net.BCrypt.HashPassword(request.Password),
            Role = UserRole.Teacher,
            IsActive = true
        };

        var teacher = new Teacher
        {
            AcademyId = academyId,
            UserId = user.Id,
            FullName = fullName,
            IsActive = true
        };

        foreach (var modality in modalities)
        {
            teacher.TeacherModalities.Add(new TeacherModality
            {
                TeacherId = teacher.Id,
                ModalityId = modality.Id
            });
        }

        userRepository.Add(user);
        teacherRepository.Add(teacher);
        await unitOfWork.SaveChangesAsync(ct);

        var dto = new TeacherDto(
            teacher.Id,
            user.Id,
            teacher.FullName,
            user.Email,
            user.PhoneWhatsapp,
            teacher.IsActive,
            modalities
                .OrderBy(m => m.Name)
                .Select(m => new ModalityDto(m.Id, m.Name, m.IsActive))
                .ToList());

        return ServiceResult<TeacherDto>.Created(dto, $"/api/teachers/{teacher.Id}");
    }

    public async Task<ServiceResult<IReadOnlyList<TeacherDto>>> ListTeachersAsync(
        CancellationToken ct = default)
    {
        if (tenantContext.AcademyId is null)
        {
            return ServiceResult<IReadOnlyList<TeacherDto>>.Forbidden();
        }

        var teachers = await teacherRepository.ListWithDetailsOrderedNoTrackingAsync(ct);
        var result = teachers.Select(ToDto).ToList();

        return ServiceResult<IReadOnlyList<TeacherDto>>.Ok(result);
    }

    public async Task<ServiceResult<TeacherDto>> UpdateTeacherAsync(
        Guid id,
        UpdateTeacherRequest request,
        CancellationToken ct = default)
    {
        if (tenantContext.AcademyId is null)
        {
            return ServiceResult<TeacherDto>.Forbidden();
        }

        var fullName = request.FullName?.Trim();
        if (string.IsNullOrWhiteSpace(fullName))
        {
            return ServiceResult<TeacherDto>.BadRequest(
                "INVALID_REQUEST",
                "Nome completo é obrigatório.");
        }

        var teacher = await teacherRepository.GetByIdWithDetailsAsync(id, ct);
        if (teacher is null)
        {
            return ServiceResult<TeacherDto>.NotFound(
                "TEACHER_NOT_FOUND",
                "Professor não encontrado.");
        }

        var distinctModalityIds = (request.ModalityIds ?? [])
            .Distinct()
            .ToList();

        var modalities = distinctModalityIds.Count == 0
            ? new List<Modality>()
            : await modalityRepository.GetByIdsAsync(distinctModalityIds, ct);

        if (modalities.Count != distinctModalityIds.Count)
        {
            return ServiceResult<TeacherDto>.BadRequest(
                "INVALID_MODALITY",
                "Uma ou mais modalidades informadas são inválidas.");
        }

        teacher.FullName = fullName;
        teacher.IsActive = request.IsActive;

        if (teacher.User is not null)
        {
            teacher.User.FullName = fullName;
            teacher.User.PhoneWhatsapp = string.IsNullOrWhiteSpace(request.PhoneWhatsapp)
                ? null
                : request.PhoneWhatsapp.Trim();
            teacher.User.IsActive = request.IsActive;
        }

        var desiredModalityIds = distinctModalityIds.ToHashSet();
        var toRemove = teacher.TeacherModalities
            .Where(tm => !desiredModalityIds.Contains(tm.ModalityId))
            .ToList();

        foreach (var link in toRemove)
        {
            teacher.TeacherModalities.Remove(link);
            teacherRepository.RemoveTeacherModality(link);
        }

        var existingModalityIds = teacher.TeacherModalities
            .Select(tm => tm.ModalityId)
            .ToHashSet();

        foreach (var modality in modalities)
        {
            if (!existingModalityIds.Contains(modality.Id))
            {
                teacher.TeacherModalities.Add(new TeacherModality
                {
                    TeacherId = teacher.Id,
                    ModalityId = modality.Id
                });
            }
        }

        await unitOfWork.SaveChangesAsync(ct);

        var dto = new TeacherDto(
            teacher.Id,
            teacher.UserId,
            teacher.FullName,
            teacher.User?.Email ?? string.Empty,
            teacher.User?.PhoneWhatsapp,
            teacher.IsActive,
            modalities
                .OrderBy(m => m.Name)
                .Select(m => new ModalityDto(m.Id, m.Name, m.IsActive))
                .ToList());

        return ServiceResult<TeacherDto>.Ok(dto);
    }

    private static TeacherDto ToDto(Teacher teacher) =>
        new(
            teacher.Id,
            teacher.UserId,
            teacher.FullName,
            teacher.User?.Email ?? string.Empty,
            teacher.User?.PhoneWhatsapp,
            teacher.IsActive,
            teacher.TeacherModalities
                .Where(tm => tm.Modality is not null)
                .Select(tm => tm.Modality!)
                .OrderBy(m => m.Name)
                .Select(m => new ModalityDto(m.Id, m.Name, m.IsActive))
                .ToList());
}
