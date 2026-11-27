using DojoMaster.Api.Common;
using DojoMaster.Api.Data;
using DojoMaster.Api.Data.Entities;
using Microsoft.EntityFrameworkCore;

namespace DojoMaster.Api.Features.Comorbidities;

public sealed record ComorbidityFlagDto(
    Guid Id,
    Guid StudentId,
    Guid CreatedByUserId,
    string Title,
    string? Description,
    string Severity,
    bool IsActive,
    DateTime CreatedAtUtc);

public sealed record CreateComorbidityRequest(
    string Title,
    string? Description,
    string Severity);

public sealed record UpdateComorbidityRequest(
    string Title,
    string? Description,
    string Severity,
    bool IsActive);

public static class ComorbidityEndpoints
{
    public static IEndpointRouteBuilder MapComorbidityEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapPost("/api/students/{id:guid}/comorbidities", async (
            Guid id,
            CreateComorbidityRequest request,
            ITenantContext tenantContext,
            AppDbContext db,
            CancellationToken cancellationToken) =>
        {
            if (tenantContext.AcademyId is not Guid academyId || tenantContext.UserId is not Guid userId)
            {
                return Results.Json(
                    new ApiError("FORBIDDEN", "Você não tem permissão para acessar este recurso."),
                    statusCode: StatusCodes.Status403Forbidden);
            }

            var accessError = await EnsureStudentAccessForTeacherOrAdminAsync(
                id,
                userId,
                tenantContext.Role,
                db,
                cancellationToken);
            if (accessError is not null)
            {
                return accessError;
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
                return validationError!;
            }

            var flag = new ComorbidityFlag
            {
                AcademyId = academyId,
                StudentId = id,
                CreatedByUserId = userId,
                Title = title,
                Description = description,
                Severity = severity,
                IsActive = true,
                CreatedAtUtc = DateTime.UtcNow
            };

            db.ComorbidityFlags.Add(flag);
            await db.SaveChangesAsync(cancellationToken);

            var dto = ToDto(flag);
            return Results.Created($"/api/students/{id}/comorbidities/{flag.Id}", dto);
        })
        .RequireAuthorization("TeacherOrAdmin")
        .WithName("CreateComorbidityFlag");

        app.MapPut("/api/students/{id:guid}/comorbidities/{flagId:guid}", async (
            Guid id,
            Guid flagId,
            UpdateComorbidityRequest request,
            ITenantContext tenantContext,
            AppDbContext db,
            CancellationToken cancellationToken) =>
        {
            if (tenantContext.AcademyId is null || tenantContext.UserId is not Guid userId)
            {
                return Results.Json(
                    new ApiError("FORBIDDEN", "Você não tem permissão para acessar este recurso."),
                    statusCode: StatusCodes.Status403Forbidden);
            }

            var accessError = await EnsureStudentAccessForTeacherOrAdminAsync(
                id,
                userId,
                tenantContext.Role,
                db,
                cancellationToken);
            if (accessError is not null)
            {
                return accessError;
            }

            var flag = await db.ComorbidityFlags
                .FirstOrDefaultAsync(c => c.Id == flagId && c.StudentId == id, cancellationToken);

            if (flag is null)
            {
                return Results.NotFound(
                    new ApiError("COMORBIDITY_NOT_FOUND", "Alerta de comorbidade não encontrado."));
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
                return validationError!;
            }

            flag.Title = title;
            flag.Description = description;
            flag.Severity = severity;
            flag.IsActive = request.IsActive;

            await db.SaveChangesAsync(cancellationToken);

            return Results.Ok(ToDto(flag));
        })
        .RequireAuthorization("TeacherOrAdmin")
        .WithName("UpdateComorbidityFlag");

        app.MapDelete("/api/students/{id:guid}/comorbidities/{flagId:guid}", async (
            Guid id,
            Guid flagId,
            ITenantContext tenantContext,
            AppDbContext db,
            CancellationToken cancellationToken) =>
        {
            if (tenantContext.AcademyId is null || tenantContext.UserId is not Guid userId)
            {
                return Results.Json(
                    new ApiError("FORBIDDEN", "Você não tem permissão para acessar este recurso."),
                    statusCode: StatusCodes.Status403Forbidden);
            }

            var accessError = await EnsureStudentAccessForTeacherOrAdminAsync(
                id,
                userId,
                tenantContext.Role,
                db,
                cancellationToken);
            if (accessError is not null)
            {
                return accessError;
            }

            var flag = await db.ComorbidityFlags
                .FirstOrDefaultAsync(c => c.Id == flagId && c.StudentId == id, cancellationToken);

            if (flag is null)
            {
                return Results.NotFound(
                    new ApiError("COMORBIDITY_NOT_FOUND", "Alerta de comorbidade não encontrado."));
            }

            db.ComorbidityFlags.Remove(flag);
            await db.SaveChangesAsync(cancellationToken);

            return Results.NoContent();
        })
        .RequireAuthorization("TeacherOrAdmin")
        .WithName("DeleteComorbidityFlag");

        return app;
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

    private static async Task<IResult?> EnsureStudentAccessForTeacherOrAdminAsync(
        Guid studentId,
        Guid userId,
        string? role,
        AppDbContext db,
        CancellationToken cancellationToken)
    {
        var studentStatus = await db.Students
            .AsNoTracking()
            .Where(s => s.Id == studentId)
            .Select(s => (StudentStatus?)s.Status)
            .FirstOrDefaultAsync(cancellationToken);

        if (studentStatus is null)
        {
            return Results.NotFound(
                new ApiError("STUDENT_NOT_FOUND", "Aluno não encontrado."));
        }

        if (string.Equals(role, UserRole.Teacher.ToString(), StringComparison.OrdinalIgnoreCase))
        {
            var teacherId = await db.Teachers
                .AsNoTracking()
                .Where(t => t.UserId == userId)
                .Select(t => (Guid?)t.Id)
                .FirstOrDefaultAsync(cancellationToken);

            var isAssigned = teacherId is not null && await db.StudentTeachers
                .AnyAsync(st => st.StudentId == studentId && st.TeacherId == teacherId.Value, cancellationToken);

            if (!isAssigned)
            {
                return Results.Json(
                    new ApiError("FORBIDDEN", "Você não tem permissão para acessar ou alterar dados deste aluno."),
                    statusCode: StatusCodes.Status403Forbidden);
            }
        }

        if (studentStatus.Value == StudentStatus.Anonymized)
        {
            return Results.Conflict(
                new ApiError("ALREADY_ANONYMIZED", "Titular já anonimizado."));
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
        out IResult? error)
    {
        title = rawTitle?.Trim() ?? string.Empty;
        description = string.IsNullOrWhiteSpace(rawDescription) ? null : rawDescription.Trim();
        severity = ComorbiditySeverity.Info;
        error = null;

        if (string.IsNullOrWhiteSpace(title) || title.Length > 150)
        {
            error = Results.BadRequest(
                new ApiError("INVALID_REQUEST", "O título do alerta é obrigatório e deve ter no máximo 150 caracteres."));
            return false;
        }

        if (description is not null && description.Length > 1000)
        {
            error = Results.BadRequest(
                new ApiError("INVALID_REQUEST", "A descrição do alerta deve ter no máximo 1000 caracteres."));
            return false;
        }

        var trimmedSeverity = rawSeverity?.Trim();
        if (string.IsNullOrWhiteSpace(trimmedSeverity)
            || int.TryParse(trimmedSeverity, out _)
            || !Enum.TryParse<ComorbiditySeverity>(trimmedSeverity, ignoreCase: true, out severity)
            || !Enum.IsDefined(severity))
        {
            error = Results.BadRequest(
                new ApiError("INVALID_REQUEST", "Severidade inválida. Valores aceitos: Info, Attention ou Critical."));
            return false;
        }

        return true;
    }
}
