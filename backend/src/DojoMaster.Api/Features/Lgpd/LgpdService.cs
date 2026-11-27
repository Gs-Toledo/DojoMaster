using DojoMaster.Api.Common;
using DojoMaster.Api.Common.Storage;
using DojoMaster.Api.Data;
using DojoMaster.Api.Data.Entities;
using Microsoft.EntityFrameworkCore;

namespace DojoMaster.Api.Features.Lgpd;

public sealed record LgpdDeletionResult(
    bool IsSuccess,
    int StatusCode,
    ApiError? Error = null)
{
    public static LgpdDeletionResult Success() => new(true, StatusCodes.Status204NoContent);

    public static LgpdDeletionResult Fail(int statusCode, string errorCode, string message) =>
        new(false, statusCode, new ApiError(errorCode, message));
}

public sealed record LgpdExportStudentDto(
    Guid Id,
    string FullName,
    string? Cpf,
    DateOnly BirthDate,
    Sex Sex,
    string? Email,
    string? Phone,
    string? AddressJson,
    DateOnly EnrollmentDate,
    PlanType PlanType,
    PaymentMethodPreference PaymentMethod,
    StudentStatus Status,
    string? OtherModalityName,
    DateTime? LgpdConsentAcceptedAtUtc,
    string? LgpdConsentVersion,
    DateTime? WaiverAcceptedAtUtc,
    MedicalCertificateStatus MedicalCertificateStatus,
    DateOnly? MedicalCertificateValidUntil,
    DateTime? InactivatedAtUtc,
    DateTime? DataRetentionUntilUtc,
    DateTime? AnonymizedAtUtc);

public sealed record LgpdExportParqDto(
    Guid Id,
    bool Q1HeartBp,
    bool Q2ChestPain,
    bool Q3Dizziness,
    bool Q4BoneJoint,
    bool Q5ContinuousMedication,
    bool Q6HeartBpTreatment,
    bool Q7SurgeryOrTreatment,
    bool Q8OtherReason,
    bool HasPositiveAnswer,
    string? Location,
    DateTime SignedAtUtc);

public sealed record LgpdExportComorbidityDto(
    Guid Id,
    string Title,
    string? Description,
    ComorbiditySeverity Severity,
    bool IsActive,
    DateTime CreatedAtUtc);

public sealed record LgpdExportDto(
    DateTime ExportedAtUtc,
    Guid AcademyId,
    string AcademyName,
    LgpdExportStudentDto Student,
    IReadOnlyList<string> Modalities,
    IReadOnlyList<LgpdExportParqDto> ParqForms,
    IReadOnlyList<LgpdExportComorbidityDto> Comorbidities);

public interface ILgpdService
{
    Task<LgpdDeletionResult> AnonymizeStudentAsync(
        Guid academyId,
        Guid studentId,
        string performedByRole,
        bool isAutoPurge = false,
        CancellationToken ct = default);

    Task<int> RunRetentionPurgeAsync(
        DateTime utcNow,
        CancellationToken ct = default);

    Task<LgpdExportDto?> ExportStudentDataAsync(
        Guid academyId,
        Guid studentId,
        string performedByRole,
        CancellationToken ct = default);
}

public sealed class LgpdService(
    AppDbContext db,
    IFileStorage fileStorage) : ILgpdService
{
    public const string AnonymizedDisplayName = "Titular Anonimizado";

    public async Task<LgpdDeletionResult> AnonymizeStudentAsync(
        Guid academyId,
        Guid studentId,
        string performedByRole,
        bool isAutoPurge = false,
        CancellationToken ct = default)
    {
        var student = await db.Students
            .IgnoreQueryFilters()
            .AsSplitQuery()
            .Include(s => s.ParqForms)
            .Include(s => s.ComorbidityFlags)
            .FirstOrDefaultAsync(s => s.Id == studentId && s.AcademyId == academyId, ct);

        if (student is null)
        {
            return LgpdDeletionResult.Fail(
                StatusCodes.Status404NotFound,
                "STUDENT_NOT_FOUND",
                "Aluno não encontrado.");
        }

        if (student.Status == StudentStatus.Anonymized)
        {
            return LgpdDeletionResult.Fail(
                StatusCodes.Status409Conflict,
                "ALREADY_ANONYMIZED",
                "Os dados deste titular já foram anonimizados.");
        }

        if (student.Status != StudentStatus.Inactive)
        {
            return LgpdDeletionResult.Fail(
                StatusCodes.Status409Conflict,
                "ACTIVE_ENROLLMENT_DELETE_BLOCKED",
                "A exclusão de dados só é permitida após a inativação da matrícula.");
        }

        var utcNow = DateTime.UtcNow;
        var storageKeysToDelete = new[]
            {
                student.AvatarUrl,
                student.MedicalCertificateUrl,
                student.WaiverStudentSignatureUrl,
                student.WaiverGuardianSignatureUrl
            }
            .Where(IsDeletableStorageKey)
            .Select(k => k!)
            .Distinct(StringComparer.Ordinal)
            .ToList();

        // Purge sensitive health data (PAR-Q + comorbidities)
        if (student.ParqForms.Count > 0)
        {
            db.ParqForms.RemoveRange(student.ParqForms);
        }

        if (student.ComorbidityFlags.Count > 0)
        {
            db.ComorbidityFlags.RemoveRange(student.ComorbidityFlags);
        }

        // Anonymize PII fields on Student
        student.Status = StudentStatus.Anonymized;
        student.FullName = AnonymizedDisplayName;
        student.Cpf = null;
        student.Email = null;
        student.Phone = null;
        student.AddressJson = null;
        student.AvatarUrl = null;
        student.MedicalCertificateUrl = null;
        student.MedicalCertificateStatus = MedicalCertificateStatus.NotRequired;
        student.MedicalCertificateValidUntil = null;
        student.WaiverStudentSignatureUrl = null;
        student.WaiverGuardianSignatureUrl = null;
        student.WaiverIp = null;
        student.OtherModalityName = null;
        student.DeletionRequestedAtUtc ??= utcNow;
        student.AnonymizedAtUtc = utcNow;

        // Deactivate the student's own User only if not guardian (or user) of any other non-anonymized student
        if (student.UserId is Guid studentUserId)
        {
            var hasOtherNonAnonymizedLinks = await db.Students
                .IgnoreQueryFilters()
                .AnyAsync(
                    s => s.Id != student.Id
                        && (s.GuardianUserId == studentUserId || s.UserId == studentUserId)
                        && s.Status != StudentStatus.Anonymized,
                    ct);

            if (!hasOtherNonAnonymizedLinks)
            {
                var user = await db.Users
                    .FirstOrDefaultAsync(u => u.Id == studentUserId && u.AcademyId == academyId, ct);

                if (user is not null)
                {
                    user.IsActive = false;

                    var activeTokens = await db.RefreshTokens
                        .Where(rt => rt.UserId == studentUserId && rt.RevokedAtUtc == null)
                        .ToListAsync(ct);

                    foreach (var token in activeTokens)
                    {
                        token.RevokedAtUtc = utcNow;
                    }
                }
            }
        }

        // Write strictly PII-free LGPD audit trail
        var safeRole = string.IsNullOrWhiteSpace(performedByRole) ? "System" : performedByRole.Trim();

        db.LgpdAuditLogs.AddRange(
            new LgpdAuditLog
            {
                AcademyId = academyId,
                SubjectStudentId = student.Id,
                Action = isAutoPurge ? LgpdAuditAction.RetentionAutoPurge : LgpdAuditAction.DeletionRequested,
                PerformedByRole = safeRole,
                ExecutedAtUtc = utcNow
            },
            new LgpdAuditLog
            {
                AcademyId = academyId,
                SubjectStudentId = student.Id,
                Action = LgpdAuditAction.HealthDataPurged,
                PerformedByRole = safeRole,
                ExecutedAtUtc = utcNow
            },
            new LgpdAuditLog
            {
                AcademyId = academyId,
                SubjectStudentId = student.Id,
                Action = LgpdAuditAction.PiiAnonymized,
                PerformedByRole = safeRole,
                ExecutedAtUtc = utcNow
            });

        await db.SaveChangesAsync(ct);

        // Physically remove files from IFileStorage
        foreach (var storageKey in storageKeysToDelete)
        {
            try
            {
                await fileStorage.DeleteAsync(storageKey, ct);
            }
            catch (InvalidOperationException)
            {
                // Ignore non-storage-key values (e.g. external/invalid paths).
            }
        }

        return LgpdDeletionResult.Success();
    }

    public async Task<int> RunRetentionPurgeAsync(
        DateTime utcNow,
        CancellationToken ct = default)
    {
        var expiredStudents = await db.Students
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Where(s =>
                s.Status == StudentStatus.Inactive
                && s.DataRetentionUntilUtc != null
                && s.DataRetentionUntilUtc <= utcNow)
            .Select(s => new { s.Id, s.AcademyId })
            .ToListAsync(ct);

        var purgedCount = 0;
        foreach (var student in expiredStudents)
        {
            var result = await AnonymizeStudentAsync(
                student.AcademyId,
                student.Id,
                performedByRole: "System",
                isAutoPurge: true,
                ct);

            if (result.IsSuccess)
            {
                purgedCount++;
            }
        }

        return purgedCount;
    }

    public async Task<LgpdExportDto?> ExportStudentDataAsync(
        Guid academyId,
        Guid studentId,
        string performedByRole,
        CancellationToken ct = default)
    {
        var student = await db.Students
            .IgnoreQueryFilters()
            .AsNoTracking()
            .AsSplitQuery()
            .Include(s => s.Academy)
            .Include(s => s.StudentModalities)
                .ThenInclude(sm => sm.Modality)
            .Include(s => s.ParqForms)
            .Include(s => s.ComorbidityFlags)
            .FirstOrDefaultAsync(s => s.Id == studentId && s.AcademyId == academyId, ct);

        if (student is null)
        {
            return null;
        }

        var utcNow = DateTime.UtcNow;
        var safeRole = string.IsNullOrWhiteSpace(performedByRole) ? "Member" : performedByRole.Trim();

        db.LgpdAuditLogs.Add(new LgpdAuditLog
        {
            AcademyId = academyId,
            SubjectStudentId = student.Id,
            Action = LgpdAuditAction.ExportRequested,
            PerformedByRole = safeRole,
            ExecutedAtUtc = utcNow
        });

        await db.SaveChangesAsync(ct);

        var modalities = student.StudentModalities
            .Where(sm => sm.Modality is not null)
            .Select(sm => sm.Modality!.Name)
            .OrderBy(n => n)
            .ToList();

        var parqForms = student.ParqForms
            .OrderByDescending(p => p.SignedAtUtc)
            .Select(p => new LgpdExportParqDto(
                p.Id,
                p.Q1HeartBp,
                p.Q2ChestPain,
                p.Q3Dizziness,
                p.Q4BoneJoint,
                p.Q5ContinuousMedication,
                p.Q6HeartBpTreatment,
                p.Q7SurgeryOrTreatment,
                p.Q8OtherReason,
                p.HasPositiveAnswer,
                p.Location,
                p.SignedAtUtc))
            .ToList();

        var comorbidities = student.ComorbidityFlags
            .OrderByDescending(c => c.CreatedAtUtc)
            .Select(c => new LgpdExportComorbidityDto(
                c.Id,
                c.Title,
                c.Description,
                c.Severity,
                c.IsActive,
                c.CreatedAtUtc))
            .ToList();

        return new LgpdExportDto(
            ExportedAtUtc: utcNow,
            AcademyId: academyId,
            AcademyName: student.Academy?.Name ?? string.Empty,
            Student: new LgpdExportStudentDto(
                student.Id,
                student.FullName,
                student.Cpf,
                student.BirthDate,
                student.Sex,
                student.Email,
                student.Phone,
                student.AddressJson,
                student.EnrollmentDate,
                student.PlanType,
                student.PaymentMethod,
                student.Status,
                student.OtherModalityName,
                student.LgpdConsentAcceptedAtUtc,
                student.LgpdConsentVersion,
                student.WaiverAcceptedAtUtc,
                student.MedicalCertificateStatus,
                student.MedicalCertificateValidUntil,
                student.InactivatedAtUtc,
                student.DataRetentionUntilUtc,
                student.AnonymizedAtUtc),
            Modalities: modalities,
            ParqForms: parqForms,
            Comorbidities: comorbidities);
    }

    private static bool IsDeletableStorageKey(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return false;
        }

        var trimmed = value.Trim();
        return !trimmed.StartsWith("http://", StringComparison.OrdinalIgnoreCase)
            && !trimmed.StartsWith("https://", StringComparison.OrdinalIgnoreCase);
    }
}
