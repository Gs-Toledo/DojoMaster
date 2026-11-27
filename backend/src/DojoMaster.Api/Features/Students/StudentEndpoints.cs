using DojoMaster.Api.Common;
using DojoMaster.Api.Common.Storage;
using DojoMaster.Api.Data;
using DojoMaster.Api.Data.Entities;
using DojoMaster.Api.Features.Lgpd;
using Microsoft.EntityFrameworkCore;

namespace DojoMaster.Api.Features.Students;

public sealed record UpdateStudentTeachersRequest(IReadOnlyList<Guid> TeacherIds);

public sealed record UpdateStudentStatusRequest(string Status);

public sealed record UploadMedicalCertificateRequest(string FileBase64, string ContentType);

public sealed record MedicalCertificateReviewRequest(string Decision, DateOnly? ValidUntil);

public static class StudentEndpoints
{
    public const int MaxMedicalCertificateBytes = 5 * 1024 * 1024; // 5 MB
    private static readonly int MaxMedicalCertificateBase64Length = ((MaxMedicalCertificateBytes + 2) / 3) * 4;
    private static readonly HashSet<string> AllowedMedicalCertificateMimeTypes = new(StringComparer.OrdinalIgnoreCase)
    {
        "application/pdf",
        "image/png",
        "image/jpeg",
        "image/jpg",
        "image/webp"
    };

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
            var result = await enrollmentService.EnrollAsync(
                academyId,
                request,
                clientIp,
                isPublicEnrollment: false,
                ct: cancellationToken);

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
            IFileStorage fileStorage,
            CancellationToken cancellationToken) =>
        {
            if (tenantContext.AcademyId is null)
            {
                return Results.Json(
                    new ApiError("FORBIDDEN", "Você não tem permissão para acessar este recurso."),
                    statusCode: StatusCodes.Status403Forbidden);
            }

            var today = DateOnly.FromDateTime(DateTime.UtcNow);
            var students = await IncludeStudentDetails(db.Students.AsNoTracking())
                .OrderBy(s => s.FullName)
                .ToListAsync(cancellationToken);

            var result = students
                .Select(s => EnrollmentService.ToDetailDto(s, today, fileStorage))
                .ToList();

            return Results.Ok(result);
        })
        .RequireAuthorization("AdminOnly")
        .WithName("GetStudents");

        app.MapGet("/api/students/{id:guid}", async (
            Guid id,
            ITenantContext tenantContext,
            AppDbContext db,
            IFileStorage fileStorage,
            CancellationToken cancellationToken) =>
        {
            if (tenantContext.AcademyId is null || tenantContext.UserId is not Guid userId)
            {
                return Results.Json(
                    new ApiError("FORBIDDEN", "Você não tem permissão para acessar este recurso."),
                    statusCode: StatusCodes.Status403Forbidden);
            }

            var student = await IncludeStudentDetails(db.Students.AsNoTracking())
                .FirstOrDefaultAsync(s => s.Id == id, cancellationToken);

            if (student is null)
            {
                return Results.NotFound(
                    new ApiError("STUDENT_NOT_FOUND", "Aluno não encontrado."));
            }

            var role = tenantContext.Role;
            if (string.Equals(role, UserRole.Admin.ToString(), StringComparison.OrdinalIgnoreCase))
            {
                // Admin has access to all students in the current academy
            }
            else if (string.Equals(role, UserRole.Teacher.ToString(), StringComparison.OrdinalIgnoreCase))
            {
                var teacherId = await db.Teachers
                    .AsNoTracking()
                    .Where(t => t.UserId == userId)
                    .Select(t => (Guid?)t.Id)
                    .FirstOrDefaultAsync(cancellationToken);

                var isAssigned = teacherId is not null
                    && student.StudentTeachers.Any(st => st.TeacherId == teacherId.Value);

                if (!isAssigned)
                {
                    return Results.Json(
                        new ApiError("FORBIDDEN", "Você não tem permissão para acessar este aluno."),
                        statusCode: StatusCodes.Status403Forbidden);
                }
            }
            else
            {
                var isOwnerOrGuardian = student.UserId == userId || student.GuardianUserId == userId;
                if (!isOwnerOrGuardian)
                {
                    return Results.Json(
                        new ApiError("FORBIDDEN", "Você não tem permissão para acessar este aluno."),
                        statusCode: StatusCodes.Status403Forbidden);
                }
            }

            var today = DateOnly.FromDateTime(DateTime.UtcNow);
            return Results.Ok(EnrollmentService.ToDetailDto(student, today, fileStorage));
        })
        .RequireAuthorization("Authenticated")
        .WithName("GetStudentById");

        app.MapPut("/api/students/{id:guid}/teachers", async (
            Guid id,
            UpdateStudentTeachersRequest request,
            ITenantContext tenantContext,
            AppDbContext db,
            IFileStorage fileStorage,
            CancellationToken cancellationToken) =>
        {
            if (tenantContext.AcademyId is null)
            {
                return Results.Json(
                    new ApiError("FORBIDDEN", "Você não tem permissão para acessar este recurso."),
                    statusCode: StatusCodes.Status403Forbidden);
            }

            var student = await IncludeStudentDetails(db.Students)
                .FirstOrDefaultAsync(s => s.Id == id, cancellationToken);

            if (student is null)
            {
                return Results.NotFound(
                    new ApiError("STUDENT_NOT_FOUND", "Aluno não encontrado."));
            }

            if (student.Status == StudentStatus.Anonymized)
            {
                return Results.Conflict(
                    new ApiError("ALREADY_ANONYMIZED", "Titular já anonimizado."));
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
                        TeacherId = teacher.Id,
                        Teacher = teacher
                    });
                }
            }

            await db.SaveChangesAsync(cancellationToken);

            var today = DateOnly.FromDateTime(DateTime.UtcNow);
            return Results.Ok(EnrollmentService.ToDetailDto(student, today, fileStorage));
        })
        .RequireAuthorization("AdminOnly")
        .WithName("UpdateStudentTeachers");

        app.MapPatch("/api/students/{id:guid}/status", async (
            Guid id,
            UpdateStudentStatusRequest request,
            ITenantContext tenantContext,
            AppDbContext db,
            IFileStorage fileStorage,
            CancellationToken cancellationToken) =>
        {
            if (tenantContext.AcademyId is null)
            {
                return Results.Json(
                    new ApiError("FORBIDDEN", "Você não tem permissão para acessar este recurso."),
                    statusCode: StatusCodes.Status403Forbidden);
            }

            var rawStatus = request.Status?.Trim();
            if (string.IsNullOrWhiteSpace(rawStatus)
                || int.TryParse(rawStatus, out _)
                || !Enum.TryParse<StudentStatus>(rawStatus, ignoreCase: true, out var parsedStatus)
                || !Enum.IsDefined(parsedStatus)
                || parsedStatus == StudentStatus.Anonymized)
            {
                return Results.BadRequest(
                    new ApiError("INVALID_STATUS", "Status inválido. Informe 'Active', 'Paused' ou 'Inactive'."));
            }

            var student = await IncludeStudentDetails(db.Students)
                .FirstOrDefaultAsync(s => s.Id == id, cancellationToken);

            if (student is null)
            {
                return Results.NotFound(
                    new ApiError("STUDENT_NOT_FOUND", "Aluno não encontrado."));
            }

            if (student.Status == StudentStatus.Anonymized)
            {
                return Results.Conflict(
                    new ApiError("ALREADY_ANONYMIZED", "Titular já anonimizado."));
            }

            var wasAlreadyInactive = student.Status == StudentStatus.Inactive;
            student.Status = parsedStatus;

            if (parsedStatus == StudentStatus.Inactive)
            {
                if (!wasAlreadyInactive || student.InactivatedAtUtc is null || student.DataRetentionUntilUtc is null)
                {
                    var utcNow = DateTime.UtcNow;
                    var retentionDays = await db.Academies
                        .AsNoTracking()
                        .Where(a => a.Id == student.AcademyId)
                        .Select(a => a.DefaultRetentionDays)
                        .FirstOrDefaultAsync(cancellationToken);

                    if (retentionDays <= 0)
                    {
                        retentionDays = 1825;
                    }

                    student.InactivatedAtUtc ??= utcNow;
                    student.DataRetentionUntilUtc ??= student.InactivatedAtUtc.Value.AddDays(retentionDays);
                }
            }
            else
            {
                student.InactivatedAtUtc = null;
                student.DataRetentionUntilUtc = null;
            }

            await db.SaveChangesAsync(cancellationToken);

            var today = DateOnly.FromDateTime(DateTime.UtcNow);
            return Results.Ok(EnrollmentService.ToDetailDto(student, today, fileStorage));
        })
        .RequireAuthorization("AdminOnly")
        .WithName("UpdateStudentStatus");

        app.MapPost("/api/students/{id:guid}/medical-certificate", async (
            Guid id,
            UploadMedicalCertificateRequest request,
            ITenantContext tenantContext,
            AppDbContext db,
            IFileStorage fileStorage,
            CancellationToken cancellationToken) =>
        {
            if (tenantContext.AcademyId is null || tenantContext.UserId is not Guid userId)
            {
                return Results.Json(
                    new ApiError("FORBIDDEN", "Você não tem permissão para acessar este recurso."),
                    statusCode: StatusCodes.Status403Forbidden);
            }

            var student = await IncludeStudentDetails(db.Students)
                .FirstOrDefaultAsync(s => s.Id == id, cancellationToken);

            if (student is null)
            {
                return Results.NotFound(
                    new ApiError("STUDENT_NOT_FOUND", "Aluno não encontrado."));
            }

            var isAdmin = string.Equals(tenantContext.Role, UserRole.Admin.ToString(), StringComparison.OrdinalIgnoreCase);
            var isOwnerOrGuardian = student.UserId == userId || student.GuardianUserId == userId;

            if (!isAdmin && !isOwnerOrGuardian)
            {
                return Results.Json(
                    new ApiError("FORBIDDEN", "Você não tem permissão para enviar atestado médico para este aluno."),
                    statusCode: StatusCodes.Status403Forbidden);
            }

            if (student.Status == StudentStatus.Anonymized)
            {
                return Results.Conflict(
                    new ApiError("ALREADY_ANONYMIZED", "Titular já anonimizado."));
            }

            var contentType = request.ContentType?.Trim();
            if (string.IsNullOrWhiteSpace(contentType)
                || !AllowedMedicalCertificateMimeTypes.Contains(contentType)
                || string.IsNullOrWhiteSpace(request.FileBase64)
                || !TryDecodeMedicalCertificate(request.FileBase64, out var fileBytes))
            {
                return Results.BadRequest(
                    new ApiError(
                        "INVALID_MEDICAL_CERTIFICATE",
                        "Atestado médico inválido. Envie PDF, PNG, JPEG ou WEBP com até 5 MB."));
            }

            string? savedStorageKey = null;
            var previousStorageKey = student.MedicalCertificateUrl;

            try
            {
                await using var stream = new MemoryStream(fileBytes!);
                savedStorageKey = await fileStorage.SaveStreamAsync(
                    $"medical-certificates/{student.AcademyId:N}",
                    $"cert-{student.Id:N}",
                    stream,
                    contentType,
                    cancellationToken);

                student.MedicalCertificateUrl = savedStorageKey;
                student.MedicalCertificateStatus = MedicalCertificateStatus.PendingReview;
                student.MedicalCertificateValidUntil = null;

                await db.SaveChangesAsync(cancellationToken);
            }
            catch
            {
                if (!string.IsNullOrWhiteSpace(savedStorageKey))
                {
                    try
                    {
                        await fileStorage.DeleteAsync(savedStorageKey, CancellationToken.None);
                    }
                    catch
                    {
                        // Best-effort orphan cleanup; preserve original exception.
                    }
                }

                throw;
            }

            if (!string.IsNullOrWhiteSpace(previousStorageKey)
                && !string.Equals(previousStorageKey, savedStorageKey, StringComparison.Ordinal)
                && LgpdService.IsAcademyScopedStorageKey(previousStorageKey, student.AcademyId))
            {
                try
                {
                    await fileStorage.DeleteAsync(previousStorageKey, CancellationToken.None);
                }
                catch
                {
                    // Best-effort cleanup of replaced certificate.
                }
            }

            var today = DateOnly.FromDateTime(DateTime.UtcNow);
            return Results.Ok(EnrollmentService.ToDetailDto(student, today, fileStorage));
        })
        .RequireAuthorization("Authenticated")
        .WithName("UploadMedicalCertificate");

        app.MapPatch("/api/students/{id:guid}/medical-certificate/review", async (
            Guid id,
            MedicalCertificateReviewRequest request,
            ITenantContext tenantContext,
            AppDbContext db,
            IFileStorage fileStorage,
            CancellationToken cancellationToken) =>
        {
            if (tenantContext.AcademyId is null)
            {
                return Results.Json(
                    new ApiError("FORBIDDEN", "Você não tem permissão para acessar este recurso."),
                    statusCode: StatusCodes.Status403Forbidden);
            }

            var decision = request.Decision?.Trim();
            var isApproved = string.Equals(decision, "Approved", StringComparison.OrdinalIgnoreCase);
            var isRejected = string.Equals(decision, "Rejected", StringComparison.OrdinalIgnoreCase);

            if (!isApproved && !isRejected)
            {
                return Results.BadRequest(
                    new ApiError("INVALID_REVIEW_STATUS", "Status de revisão inválido. Informe 'Approved' ou 'Rejected'."));
            }

            var student = await IncludeStudentDetails(db.Students)
                .FirstOrDefaultAsync(s => s.Id == id, cancellationToken);

            if (student is null)
            {
                return Results.NotFound(
                    new ApiError("STUDENT_NOT_FOUND", "Aluno não encontrado."));
            }

            if (student.Status == StudentStatus.Anonymized)
            {
                return Results.Conflict(
                    new ApiError("ALREADY_ANONYMIZED", "Titular já anonimizado."));
            }

            student.MedicalCertificateStatus = isApproved
                ? MedicalCertificateStatus.Approved
                : MedicalCertificateStatus.Rejected;
            student.MedicalCertificateValidUntil = isApproved ? request.ValidUntil : null;

            await db.SaveChangesAsync(cancellationToken);

            var today = DateOnly.FromDateTime(DateTime.UtcNow);
            return Results.Ok(EnrollmentService.ToDetailDto(student, today, fileStorage));
        })
        .RequireAuthorization("AdminOnly")
        .WithName("ReviewMedicalCertificate");

        app.MapGet("/api/me/profiles", async (
            ITenantContext tenantContext,
            AppDbContext db,
            IFileStorage fileStorage,
            CancellationToken cancellationToken) =>
        {
            if (tenantContext.AcademyId is null || tenantContext.UserId is not Guid userId)
            {
                return Results.Json(
                    new ApiError("FORBIDDEN", "Você não tem permissão para acessar este recurso."),
                    statusCode: StatusCodes.Status403Forbidden);
            }

            var today = DateOnly.FromDateTime(DateTime.UtcNow);
            var profiles = await IncludeStudentDetails(db.Students.AsNoTracking())
                .Where(s => s.UserId == userId || s.GuardianUserId == userId)
                .OrderBy(s => s.FullName)
                .ToListAsync(cancellationToken);

            var result = profiles
                .Select(s => EnrollmentService.ToDetailDto(s, today, fileStorage))
                .ToList();

            return Results.Ok(result);
        })
        .RequireAuthorization("Authenticated")
        .WithName("GetMyProfiles");

        app.MapGet("/api/teacher/students", async (
            bool? hasComorbidity,
            bool? medicalCertPending,
            string? status,
            ITenantContext tenantContext,
            AppDbContext db,
            IFileStorage fileStorage,
            CancellationToken cancellationToken) =>
        {
            if (tenantContext.AcademyId is null || tenantContext.UserId is not Guid userId)
            {
                return Results.Json(
                    new ApiError("FORBIDDEN", "Você não tem permissão para acessar este recurso."),
                    statusCode: StatusCodes.Status403Forbidden);
            }

            StudentStatus? parsedStatus = null;
            if (!string.IsNullOrWhiteSpace(status))
            {
                var trimmedStatus = status.Trim();
                if (int.TryParse(trimmedStatus, out _)
                    || !Enum.TryParse<StudentStatus>(trimmedStatus, ignoreCase: true, out var statusValue)
                    || !Enum.IsDefined(statusValue))
                {
                    return Results.BadRequest(
                        new ApiError("INVALID_REQUEST", "Status de aluno inválido."));
                }

                parsedStatus = statusValue;
            }

            IQueryable<Student> query = IncludeStudentDetails(db.Students.AsNoTracking());

            if (string.Equals(tenantContext.Role, UserRole.Teacher.ToString(), StringComparison.OrdinalIgnoreCase))
            {
                var teacherId = await db.Teachers
                    .AsNoTracking()
                    .Where(t => t.UserId == userId)
                    .Select(t => (Guid?)t.Id)
                    .FirstOrDefaultAsync(cancellationToken);

                if (teacherId is null)
                {
                    return Results.Ok(Array.Empty<StudentDetailDto>());
                }

                var currentTeacherId = teacherId.Value;
                query = query.Where(s => s.StudentTeachers.Any(st => st.TeacherId == currentTeacherId));
            }

            if (hasComorbidity.HasValue)
            {
                query = hasComorbidity.Value
                    ? query.Where(s => s.ComorbidityFlags.Any(c => c.IsActive))
                    : query.Where(s => !s.ComorbidityFlags.Any(c => c.IsActive));
            }

            if (medicalCertPending.HasValue)
            {
                query = medicalCertPending.Value
                    ? query.Where(s =>
                        s.MedicalCertificateStatus == MedicalCertificateStatus.PendingUpload
                        || s.MedicalCertificateStatus == MedicalCertificateStatus.PendingReview)
                    : query.Where(s =>
                        s.MedicalCertificateStatus != MedicalCertificateStatus.PendingUpload
                        && s.MedicalCertificateStatus != MedicalCertificateStatus.PendingReview);
            }

            if (parsedStatus.HasValue)
            {
                var filterStatus = parsedStatus.Value;
                query = query.Where(s => s.Status == filterStatus);
            }

            var today = DateOnly.FromDateTime(DateTime.UtcNow);
            var students = await query
                .OrderBy(s => s.FullName)
                .ToListAsync(cancellationToken);

            var result = students
                .Select(s => EnrollmentService.ToDetailDto(s, today, fileStorage))
                .ToList();

            return Results.Ok(result);
        })
        .RequireAuthorization("TeacherOrAdmin")
        .WithName("GetTeacherStudents");

        return app;
    }

    private static IQueryable<Student> IncludeStudentDetails(IQueryable<Student> query) =>
        query
            .AsSplitQuery()
            .Include(s => s.StudentModalities)
                .ThenInclude(sm => sm.Modality)
            .Include(s => s.StudentTeachers)
                .ThenInclude(st => st.Teacher)
            .Include(s => s.ParqForms)
            .Include(s => s.ComorbidityFlags);

    private static bool TryDecodeMedicalCertificate(string base64Content, out byte[]? bytes)
    {
        bytes = null;
        var raw = base64Content.Trim();
        var commaIndex = raw.IndexOf(',');
        if (commaIndex >= 0)
        {
            raw = raw[(commaIndex + 1)..];
        }

        if (raw.Length == 0 || raw.Length > MaxMedicalCertificateBase64Length)
        {
            return false;
        }

        try
        {
            var decoded = Convert.FromBase64String(raw);
            if (decoded.Length == 0 || decoded.Length > MaxMedicalCertificateBytes)
            {
                return false;
            }

            bytes = decoded;
            return true;
        }
        catch (FormatException)
        {
            return false;
        }
    }
}
