using System.Text.Json;
using DojoMaster.Domain.Enums;
using DojoMaster.Domain.Rules;
using DojoMaster.Services.Abstractions;
using DojoMaster.Services.Abstractions.Repositories;
using DojoMaster.Services.Common;
using DojoMaster.Services.DTOs;

namespace DojoMaster.Services.Services;

public interface IEnrollmentPdfService
{
    Task<ServiceResult<GeneratedPdfResult>> GenerateStudentEnrollmentPdfAsync(
        Guid studentId,
        CancellationToken ct = default);
}

public sealed class EnrollmentPdfService(
    ITenantContext tenantContext,
    IStudentRepository studentRepository,
    ITeacherRepository teacherRepository,
    IAcademyRepository academyRepository,
    IFileStorage fileStorage,
    IEnrollmentPdfGenerator pdfGenerator) : IEnrollmentPdfService
{
    public async Task<ServiceResult<GeneratedPdfResult>> GenerateStudentEnrollmentPdfAsync(
        Guid studentId,
        CancellationToken ct = default)
    {
        if (tenantContext.AcademyId is null || tenantContext.UserId is not Guid userId)
        {
            return ServiceResult<GeneratedPdfResult>.Forbidden();
        }

        var student = await studentRepository.GetByIdForPdfNoTrackingAsync(studentId, ct);
        if (student is null)
        {
            return ServiceResult<GeneratedPdfResult>.NotFound("STUDENT_NOT_FOUND", "Aluno não encontrado.");
        }

        var role = tenantContext.Role;
        if (string.Equals(role, UserRole.Admin.ToString(), StringComparison.OrdinalIgnoreCase))
        {
            // Admin has access to all students in the current academy
        }
        else if (string.Equals(role, UserRole.Teacher.ToString(), StringComparison.OrdinalIgnoreCase))
        {
            var teacherId = await teacherRepository.GetTeacherIdByUserIdNoTrackingAsync(userId, ct);
            var isAssigned = teacherId is not null
                && student.StudentTeachers.Any(st => st.TeacherId == teacherId.Value);

            if (!isAssigned)
            {
                return ServiceResult<GeneratedPdfResult>.Forbidden(
                    "Você não tem permissão para acessar a ficha deste aluno.");
            }
        }
        else
        {
            var isOwnerOrGuardian = student.UserId == userId || student.GuardianUserId == userId;
            if (!isOwnerOrGuardian)
            {
                return ServiceResult<GeneratedPdfResult>.Forbidden(
                    "Você não tem permissão para acessar a ficha deste aluno.");
            }
        }

        if (student.Status == StudentStatus.Anonymized)
        {
            return ServiceResult<GeneratedPdfResult>.Conflict("ALREADY_ANONYMIZED", "Titular já anonimizado.");
        }

        var academy = student.Academy
            ?? await academyRepository.GetByIdNoTrackingAsync(student.AcademyId, ct);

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
                guardianFullName = await studentRepository.GetFullNameByUserIdNoTrackingAsync(
                    student.GuardianUser.Id,
                    ct);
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
                ct);
        }

        byte[]? guardianSignatureBytes = null;
        if (!string.IsNullOrWhiteSpace(student.WaiverGuardianSignatureUrl))
        {
            guardianSignatureBytes = await fileStorage.ReadBytesAsync(
                student.WaiverGuardianSignatureUrl,
                ct);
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
        return ServiceResult<GeneratedPdfResult>.Ok(new GeneratedPdfResult(pdfBytes, $"ficha-{student.Id}.pdf"));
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
