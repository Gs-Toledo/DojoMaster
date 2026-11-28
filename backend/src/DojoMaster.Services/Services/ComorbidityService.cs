using DojoMaster.Domain.Entities;
using DojoMaster.Domain.Enums;
using DojoMaster.Services.Abstractions;
using DojoMaster.Services.Abstractions.Repositories;
using DojoMaster.Services.Common;
using DojoMaster.Services.DTOs;

namespace DojoMaster.Services.Services;

public interface IComorbidityService
{
    Task<ServiceResult<ComorbidityFlagDto>> CreateAsync(
        Guid studentId,
        CreateComorbidityRequest request,
        CancellationToken ct = default);

    Task<ServiceResult<ComorbidityFlagDto>> UpdateAsync(
        Guid studentId,
        Guid flagId,
        UpdateComorbidityRequest request,
        CancellationToken ct = default);

    Task<ServiceResult> DeleteAsync(
        Guid studentId,
        Guid flagId,
        CancellationToken ct = default);
}

public sealed class ComorbidityService(
    ITenantContext tenantContext,
    IStudentRepository studentRepository,
    ITeacherRepository teacherRepository,
    IComorbidityRepository comorbidityRepository,
    IUnitOfWork unitOfWork) : IComorbidityService
{
    public async Task<ServiceResult<ComorbidityFlagDto>> CreateAsync(
        Guid studentId,
        CreateComorbidityRequest request,
        CancellationToken ct = default)
    {
        if (tenantContext.AcademyId is not Guid academyId || tenantContext.UserId is not Guid userId)
        {
            return ServiceResult<ComorbidityFlagDto>.Forbidden();
        }

        var accessError = await EnsureStudentAccessForTeacherOrAdminAsync(studentId, userId, tenantContext.Role, ct);
        if (accessError is not null)
        {
            return ServiceResult<ComorbidityFlagDto>.Fail(accessError.StatusCode, accessError.Error);
        }

        if (!TryValidateComorbidityInput(
            request.Title,
            request.Description,
            request.Severity,
            out var title,
            out var description,
            out var severity,
            out var validationError))
        {
            return ServiceResult<ComorbidityFlagDto>.Fail(validationError!.StatusCode, validationError.Error);
        }

        var flag = new ComorbidityFlag
        {
            AcademyId = academyId,
            StudentId = studentId,
            CreatedByUserId = userId,
            Title = title,
            Description = description,
            Severity = severity,
            IsActive = true,
            CreatedAtUtc = DateTime.UtcNow
        };

        comorbidityRepository.Add(flag);
        await unitOfWork.SaveChangesAsync(ct);

        var dto = ToDto(flag);
        return ServiceResult<ComorbidityFlagDto>.Created(dto, $"/api/students/{studentId}/comorbidities/{flag.Id}");
    }

    public async Task<ServiceResult<ComorbidityFlagDto>> UpdateAsync(
        Guid studentId,
        Guid flagId,
        UpdateComorbidityRequest request,
        CancellationToken ct = default)
    {
        if (tenantContext.AcademyId is null || tenantContext.UserId is not Guid userId)
        {
            return ServiceResult<ComorbidityFlagDto>.Forbidden();
        }

        var accessError = await EnsureStudentAccessForTeacherOrAdminAsync(studentId, userId, tenantContext.Role, ct);
        if (accessError is not null)
        {
            return ServiceResult<ComorbidityFlagDto>.Fail(accessError.StatusCode, accessError.Error);
        }

        var flag = await comorbidityRepository.GetByIdAndStudentIdAsync(flagId, studentId, ct);
        if (flag is null)
        {
            return ServiceResult<ComorbidityFlagDto>.NotFound(
                "COMORBIDITY_NOT_FOUND",
                "Alerta de comorbidade não encontrado.");
        }

        if (!TryValidateComorbidityInput(
            request.Title,
            request.Description,
            request.Severity,
            out var title,
            out var description,
            out var severity,
            out var validationError))
        {
            return ServiceResult<ComorbidityFlagDto>.Fail(validationError!.StatusCode, validationError.Error);
        }

        flag.Title = title;
        flag.Description = description;
        flag.Severity = severity;
        flag.IsActive = request.IsActive;

        await unitOfWork.SaveChangesAsync(ct);

        return ServiceResult<ComorbidityFlagDto>.Ok(ToDto(flag));
    }

    public async Task<ServiceResult> DeleteAsync(
        Guid studentId,
        Guid flagId,
        CancellationToken ct = default)
    {
        if (tenantContext.AcademyId is null || tenantContext.UserId is not Guid userId)
        {
            return ServiceResult.Forbidden();
        }

        var accessError = await EnsureStudentAccessForTeacherOrAdminAsync(studentId, userId, tenantContext.Role, ct);
        if (accessError is not null)
        {
            return accessError;
        }

        var flag = await comorbidityRepository.GetByIdAndStudentIdAsync(flagId, studentId, ct);
        if (flag is null)
        {
            return ServiceResult.NotFound(
                "COMORBIDITY_NOT_FOUND",
                "Alerta de comorbidade não encontrado.");
        }

        comorbidityRepository.Remove(flag);
        await unitOfWork.SaveChangesAsync(ct);

        return ServiceResult.NoContent();
    }

    public static ComorbidityFlagDto ToDto(ComorbidityFlag flag) =>
        new(
            flag.Id,
            flag.StudentId,
            flag.CreatedByUserId,
            flag.Title,
            flag.Description,
            flag.Severity.ToString(),
            flag.IsActive,
            flag.CreatedAtUtc);

    private async Task<ServiceResult?> EnsureStudentAccessForTeacherOrAdminAsync(
        Guid studentId,
        Guid userId,
        string? role,
        CancellationToken ct)
    {
        var studentStatus = await studentRepository.GetStatusByIdNoTrackingAsync(studentId, ct);
        if (studentStatus is null)
        {
            return ServiceResult.NotFound("STUDENT_NOT_FOUND", "Aluno não encontrado.");
        }

        if (string.Equals(role, UserRole.Teacher.ToString(), StringComparison.OrdinalIgnoreCase))
        {
            var teacherId = await teacherRepository.GetTeacherIdByUserIdNoTrackingAsync(userId, ct);
            var isAssigned = teacherId is not null
                && await studentRepository.IsTeacherAssignedAsync(studentId, teacherId.Value, ct);

            if (!isAssigned)
            {
                return ServiceResult.Forbidden("Você não tem permissão para acessar ou alterar dados deste aluno.");
            }
        }

        if (studentStatus.Value == StudentStatus.Anonymized)
        {
            return ServiceResult.Conflict("ALREADY_ANONYMIZED", "Titular já anonimizado.");
        }

        return null;
    }

    private static bool TryValidateComorbidityInput(
        string? rawTitle,
        string? rawDescription,
        string? rawSeverity,
        out string title,
        out string? description,
        out ComorbiditySeverity severity,
        out ServiceResult? error)
    {
        title = rawTitle?.Trim() ?? string.Empty;
        description = string.IsNullOrWhiteSpace(rawDescription) ? null : rawDescription.Trim();
        severity = ComorbiditySeverity.Info;
        error = null;

        if (string.IsNullOrWhiteSpace(title) || title.Length > 150)
        {
            error = ServiceResult.BadRequest(
                "INVALID_REQUEST",
                "O título do alerta é obrigatório e deve ter no máximo 150 caracteres.");
            return false;
        }

        if (description is not null && description.Length > 1000)
        {
            error = ServiceResult.BadRequest(
                "INVALID_REQUEST",
                "A descrição do alerta deve ter no máximo 1000 caracteres.");
            return false;
        }

        var trimmedSeverity = rawSeverity?.Trim();
        if (string.IsNullOrWhiteSpace(trimmedSeverity)
            || int.TryParse(trimmedSeverity, out _)
            || !Enum.TryParse<ComorbiditySeverity>(trimmedSeverity, ignoreCase: true, out severity)
            || !Enum.IsDefined(severity))
        {
            error = ServiceResult.BadRequest(
                "INVALID_REQUEST",
                "Severidade inválida. Valores aceitos: Info, Attention ou Critical.");
            return false;
        }

        return true;
    }
}
