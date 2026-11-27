using DojoMaster.Api.Common;
using DojoMaster.Api.Data;
using DojoMaster.Api.Data.Entities;
using Microsoft.EntityFrameworkCore;

namespace DojoMaster.Api.Features.Lgpd;

public static class LgpdEndpoints
{
    public static IEndpointRouteBuilder MapLgpdEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapPost("/api/lgpd/students/{id:guid}/delete", async (
            Guid id,
            ITenantContext tenantContext,
            AppDbContext db,
            ILgpdService lgpdService,
            CancellationToken cancellationToken) =>
        {
            if (tenantContext.AcademyId is not Guid academyId || tenantContext.UserId is not Guid userId)
            {
                return Results.Json(
                    new ApiError("FORBIDDEN", "Você não tem permissão para acessar este recurso."),
                    statusCode: StatusCodes.Status403Forbidden);
            }

            var student = await db.Students
                .AsNoTracking()
                .FirstOrDefaultAsync(s => s.Id == id, cancellationToken);

            if (student is null)
            {
                return Results.NotFound(
                    new ApiError("STUDENT_NOT_FOUND", "Aluno não encontrado."));
            }

            if (!CanAccessLgpdStudent(tenantContext.Role, userId, student))
            {
                return Results.Json(
                    new ApiError("FORBIDDEN", "Você não tem permissão para excluir os dados deste titular."),
                    statusCode: StatusCodes.Status403Forbidden);
            }

            var result = await lgpdService.AnonymizeStudentAsync(
                academyId,
                id,
                performedByRole: tenantContext.Role ?? UserRole.Member.ToString(),
                isAutoPurge: false,
                ct: cancellationToken);

            if (!result.IsSuccess)
            {
                return Results.Json(result.Error, statusCode: result.StatusCode);
            }

            return Results.NoContent();
        })
        .RequireAuthorization("Authenticated")
        .WithName("DeleteStudentDataLgpd");

        app.MapGet("/api/lgpd/students/{id:guid}/export", async (
            Guid id,
            ITenantContext tenantContext,
            AppDbContext db,
            ILgpdService lgpdService,
            CancellationToken cancellationToken) =>
        {
            if (tenantContext.AcademyId is not Guid academyId || tenantContext.UserId is not Guid userId)
            {
                return Results.Json(
                    new ApiError("FORBIDDEN", "Você não tem permissão para acessar este recurso."),
                    statusCode: StatusCodes.Status403Forbidden);
            }

            var student = await db.Students
                .AsNoTracking()
                .FirstOrDefaultAsync(s => s.Id == id, cancellationToken);

            if (student is null)
            {
                return Results.NotFound(
                    new ApiError("STUDENT_NOT_FOUND", "Aluno não encontrado."));
            }

            if (!CanAccessLgpdStudent(tenantContext.Role, userId, student))
            {
                return Results.Json(
                    new ApiError("FORBIDDEN", "Você não tem permissão para exportar os dados deste titular."),
                    statusCode: StatusCodes.Status403Forbidden);
            }

            var exportDto = await lgpdService.ExportStudentDataAsync(
                academyId,
                id,
                performedByRole: tenantContext.Role ?? UserRole.Member.ToString(),
                ct: cancellationToken);

            if (exportDto is null)
            {
                return Results.NotFound(
                    new ApiError("STUDENT_NOT_FOUND", "Aluno não encontrado."));
            }

            return Results.Ok(exportDto);
        })
        .RequireAuthorization("Authenticated")
        .WithName("ExportStudentDataLgpd");

        return app;
    }

    private static bool CanAccessLgpdStudent(string? role, Guid currentUserId, Student student)
    {
        var isAdmin = string.Equals(role, UserRole.Admin.ToString(), StringComparison.OrdinalIgnoreCase);
        if (isAdmin)
        {
            return true;
        }

        return student.UserId == currentUserId || student.GuardianUserId == currentUserId;
    }
}
