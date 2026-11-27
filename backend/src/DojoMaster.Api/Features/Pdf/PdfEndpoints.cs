using System.Text.Json;
using DojoMaster.Api.Common;
using DojoMaster.Api.Common.Storage;
using DojoMaster.Api.Data;
using DojoMaster.Api.Data.Entities;
using DojoMaster.Api.Features.Students;
using Microsoft.EntityFrameworkCore;

namespace DojoMaster.Api.Features.Pdf;

public static class PdfEndpoints
{
    public static IEndpointRouteBuilder MapPdfEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet("/api/students/{id:guid}/enrollment-pdf", async (
            Guid id,
            ITenantContext tenantContext,
            AppDbContext db,
            IFileStorage fileStorage,
            IEnrollmentPdfGenerator pdfGenerator,
            CancellationToken cancellationToken) =>
        {
            if (tenantContext.AcademyId is null || tenantContext.UserId is not Guid userId)
            {
                return Results.Json(
                    new ApiError("FORBIDDEN", "Você não tem permissão para acessar este recurso."),
                    statusCode: StatusCodes.Status403Forbidden);
            }

            var student = await db.Students
                .AsNoTracking()
                .AsSplitQuery()
                .Include(s => s.Academy)
                .Include(s => s.GuardianUser)
                .Include(s => s.StudentModalities)
                    .ThenInclude(sm => sm.Modality)
                .Include(s => s.StudentTeachers)
                .Include(s => s.ParqForms)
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
                        new ApiError("FORBIDDEN", "Você não tem permissão para acessar a ficha deste aluno."),
                        statusCode: StatusCodes.Status403Forbidden);
                }
            }
            else
            {
                var isOwnerOrGuardian = student.UserId == userId || student.GuardianUserId == userId;
                if (!isOwnerOrGuardian)
                {
                    return Results.Json(
                        new ApiError("FORBIDDEN", "Você não tem permissão para acessar a ficha deste aluno."),
                        statusCode: StatusCodes.Status403Forbidden);
                }
            }

            if (student.Status == StudentStatus.Anonymized)
            {
                return Results.Conflict(
                    new ApiError("ALREADY_ANONYMIZED", "Titular já anonimizado."));
            }

            var academy = student.Academy
                ?? await db.Academies
                    .AsNoTracking()
                    .FirstOrDefaultAsync(a => a.Id == student.AcademyId, cancellationToken);

            var branding = new AcademyPdfBranding(
                AcademyName: academy?.Name ?? "DojoMaster",
                AddressDisplay: academy?.AddressDisplay,
                PrimaryColor: academy?.PrimaryColor ?? "#B91C1C",
                SecondaryColor: academy?.SecondaryColor ?? "#1E293B");

            var isMinor = AvatarResolver.CalculateAge(student.BirthDate, student.EnrollmentDate) < 18;

            GuardianPdfInfo? guardianInfo = null;
            if (student.GuardianUser is not null)
            {
                var guardianFullName = student.GuardianUser.FullName;
                if (string.IsNullOrWhiteSpace(guardianFullName))
                {
                    guardianFullName = await db.Students
                        .AsNoTracking()
                        .Where(s => s.UserId == student.GuardianUser.Id)
                        .Select(s => s.FullName)
                        .FirstOrDefaultAsync(cancellationToken);
                }

                guardianInfo = new GuardianPdfInfo(
                    FullName: string.IsNullOrWhiteSpace(guardianFullName)
                        ? student.GuardianUser.Email
                        : guardianFullName,
                    Rg: student.GuardianUser.Rg,
                    Cpf: student.GuardianUser.Cpf);
            }

            var selectedModalities = student.StudentModalities
                .Where(sm => sm.Modality is not null)
                .Select(sm => sm.Modality!.Name)
                .ToList();

            var latestParq = student.ParqForms
                .OrderByDescending(p => p.SignedAtUtc)
                .FirstOrDefault();

            ParqPdfInfo? parqInfo = latestParq is null
                ? null
                : new ParqPdfInfo(
                    latestParq.Q1HeartBp,
                    latestParq.Q2ChestPain,
                    latestParq.Q3Dizziness,
                    latestParq.Q4BoneJoint,
                    latestParq.Q5ContinuousMedication,
                    latestParq.Q6HeartBpTreatment,
                    latestParq.Q7SurgeryOrTreatment,
                    latestParq.Q8OtherReason,
                    latestParq.Location,
                    latestParq.SignedAtUtc);

            byte[]? studentSignatureBytes = null;
            if (!string.IsNullOrWhiteSpace(student.WaiverStudentSignatureUrl))
            {
                studentSignatureBytes = await fileStorage.ReadBytesAsync(
                    student.WaiverStudentSignatureUrl,
                    cancellationToken);
            }

            byte[]? guardianSignatureBytes = null;
            if (!string.IsNullOrWhiteSpace(student.WaiverGuardianSignatureUrl))
            {
                guardianSignatureBytes = await fileStorage.ReadBytesAsync(
                    student.WaiverGuardianSignatureUrl,
                    cancellationToken);
            }

            var model = new EnrollmentPdfModel(
                Academy: branding,
                Student: new StudentPdfInfo(
                    FullName: student.FullName,
                    Cpf: student.Cpf,
                    BirthDate: student.BirthDate,
                    Sex: student.Sex,
                    AddressDisplay: FormatAddress(student.AddressJson),
                    Email: student.Email,
                    Phone: student.Phone,
                    EnrollmentDate: student.EnrollmentDate,
                    SelectedModalities: selectedModalities,
                    OtherModalityName: student.OtherModalityName,
                    PlanType: student.PlanType,
                    PaymentMethod: student.PaymentMethod,
                    IsMinor: isMinor),
                Guardian: guardianInfo,
                Parq: parqInfo,
                StudentSignatureBytes: studentSignatureBytes,
                GuardianSignatureBytes: guardianSignatureBytes);

            var pdfBytes = pdfGenerator.Generate(model);

            return Results.File(pdfBytes, "application/pdf", $"ficha-{student.Id}.pdf");
        })
        .RequireAuthorization("Authenticated")
        .WithName("GetStudentEnrollmentPdf");

        return app;
    }

    private static string? FormatAddress(string? addressJson)
    {
        if (string.IsNullOrWhiteSpace(addressJson))
        {
            return null;
        }

        var trimmed = addressJson.Trim();
        if (!trimmed.StartsWith('{'))
        {
            return trimmed;
        }

        try
        {
            using var doc = JsonDocument.Parse(trimmed);
            if (doc.RootElement.ValueKind != JsonValueKind.Object)
            {
                return trimmed;
            }

            var parts = new List<string>();
            foreach (var prop in doc.RootElement.EnumerateObject())
            {
                if (prop.Value.ValueKind == JsonValueKind.String)
                {
                    var val = prop.Value.GetString()?.Trim();
                    if (!string.IsNullOrWhiteSpace(val))
                    {
                        parts.Add(val);
                    }
                }
            }

            return parts.Count > 0 ? string.Join(", ", parts) : trimmed;
        }
        catch (JsonException)
        {
            return trimmed;
        }
    }
}
