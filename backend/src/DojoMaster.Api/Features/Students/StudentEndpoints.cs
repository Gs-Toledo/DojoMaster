using DojoMaster.Api.Common;
using DojoMaster.Api.Data;
using DojoMaster.Api.Data.Entities;
using Microsoft.EntityFrameworkCore;

namespace DojoMaster.Api.Features.Students;

public sealed record UpdateStudentTeachersRequest(IReadOnlyList<Guid> TeacherIds);

public static class StudentEndpoints
{
    public static IEndpointRouteBuilder MapStudentEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapPost("/api/students", async (
            EnrollStudentRequest request,
            HttpContext httpContext,
            ITenantContext tenantContext,
            IEnrollmentService enrollmentService,
            CancellationToken cancellationToken) =>
        {
            if (tenantContext.AcademyId is not Guid academyId)
            {
                return Results.Json(
                    new ApiError("FORBIDDEN", "Você não tem permissão para acessar este recurso."),
                    statusCode: StatusCodes.Status403Forbidden);
            }

            var clientIp = PublicEnrollmentEndpoints.ResolveClientIp(httpContext);
            var result = await enrollmentService.EnrollAsync(academyId, request, clientIp, cancellationToken);

            if (!result.IsSuccess)
            {
                return Results.Json(result.Error, statusCode: result.StatusCode);
            }

            return Results.Created($"/api/students/{result.Student!.Id}", result.Student);
        })
        .RequireAuthorization("AdminOnly")
        .WithName("CreateStudent");

        app.MapGet("/api/students", async (
            ITenantContext tenantContext,
            AppDbContext db,
            CancellationToken cancellationToken) =>
        {
            if (tenantContext.AcademyId is null)
            {
                return Results.Json(
                    new ApiError("FORBIDDEN", "Você não tem permissão para acessar este recurso."),
                    statusCode: StatusCodes.Status403Forbidden);
            }

            var today = DateOnly.FromDateTime(DateTime.UtcNow);
            var students = await db.Students
                .AsNoTracking()
                .Include(s => s.StudentModalities)
                .Include(s => s.StudentTeachers)
                .Include(s => s.ParqForms)
                .OrderBy(s => s.FullName)
                .ToListAsync(cancellationToken);

            var result = students
                .Select(s => EnrollmentService.ToDetailDto(s, today))
                .ToList();

            return Results.Ok(result);
        })
        .RequireAuthorization("AdminOnly")
        .WithName("GetStudents");

        app.MapPut("/api/students/{id:guid}/teachers", async (
            Guid id,
            UpdateStudentTeachersRequest request,
            ITenantContext tenantContext,
            AppDbContext db,
            CancellationToken cancellationToken) =>
        {
            if (tenantContext.AcademyId is null)
            {
                return Results.Json(
                    new ApiError("FORBIDDEN", "Você não tem permissão para acessar este recurso."),
                    statusCode: StatusCodes.Status403Forbidden);
            }

            var student = await db.Students
                .Include(s => s.StudentModalities)
                .Include(s => s.StudentTeachers)
                .Include(s => s.ParqForms)
                .FirstOrDefaultAsync(s => s.Id == id, cancellationToken);

            if (student is null)
            {
                return Results.NotFound(
                    new ApiError("STUDENT_NOT_FOUND", "Aluno não encontrado."));
            }

            var distinctTeacherIds = (request.TeacherIds ?? [])
                .Distinct()
                .ToList();

            var validTeachers = distinctTeacherIds.Count == 0
                ? new List<Teacher>()
                : await db.Teachers
                    .Where(t => distinctTeacherIds.Contains(t.Id))
                    .ToListAsync(cancellationToken);

            if (validTeachers.Count != distinctTeacherIds.Count)
            {
                return Results.BadRequest(
                    new ApiError("INVALID_TEACHER", "Um ou mais professores informados são inválidos."));
            }

            var desiredTeacherIds = distinctTeacherIds.ToHashSet();
            var toRemove = student.StudentTeachers
                .Where(st => !desiredTeacherIds.Contains(st.TeacherId))
                .ToList();

            foreach (var link in toRemove)
            {
                student.StudentTeachers.Remove(link);
                db.StudentTeachers.Remove(link);
            }

            var existingTeacherIds = student.StudentTeachers
                .Select(st => st.TeacherId)
                .ToHashSet();

            foreach (var teacher in validTeachers)
            {
                if (!existingTeacherIds.Contains(teacher.Id))
                {
                    student.StudentTeachers.Add(new StudentTeacher
                    {
                        StudentId = student.Id,
                        TeacherId = teacher.Id
                    });
                }
            }

            await db.SaveChangesAsync(cancellationToken);

            var today = DateOnly.FromDateTime(DateTime.UtcNow);
            return Results.Ok(EnrollmentService.ToDetailDto(student, today));
        })
        .RequireAuthorization("AdminOnly")
        .WithName("UpdateStudentTeachers");

        return app;
    }
}
