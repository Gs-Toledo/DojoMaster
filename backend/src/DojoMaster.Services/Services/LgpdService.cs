using DojoMaster.Domain.Entities;
using DojoMaster.Domain.Enums;
using DojoMaster.Services.Abstractions;
using DojoMaster.Services.Abstractions.Repositories;
using DojoMaster.Services.Common;
using DojoMaster.Services.DTOs;

namespace DojoMaster.Services.Services;

public interface ILgpdService
{
    Task<ServiceResult> RequestDeleteStudentAsync(
        Guid studentId,
        CancellationToken ct = default);

    Task<ServiceResult<LgpdExportDto>> RequestExportStudentAsync(
        Guid studentId,
        CancellationToken ct = default);

    Task<ServiceResult> AnonymizeStudentAsync(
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
    ITenantContext tenantContext,
    IStudentRepository studentRepository,
    IUserRepository userRepository,
    IRefreshTokenRepository refreshTokenRepository,
    IComorbidityRepository comorbidityRepository,
    ILgpdAuditLogRepository auditLogRepository,
    INotificationLogRepository notificationLogRepository,
    ISubscriptionRepository subscriptionRepository,
    IInvoiceRepository invoiceRepository,
    IPaymentGateway paymentGateway,
    IUnitOfWork unitOfWork,
    IFileStorage fileStorage) : ILgpdService
{
    public const string AnonymizedDisplayName = "Titular Anonimizado";

    public async Task<ServiceResult> RequestDeleteStudentAsync(
        Guid studentId,
        CancellationToken ct = default)
    {
        if (tenantContext.AcademyId is not Guid academyId || tenantContext.UserId is not Guid userId)
        {
            return ServiceResult.Forbidden();
        }

        var student = await studentRepository.GetByIdNoTrackingAsync(studentId, ct);
        if (student is null)
        {
            return ServiceResult.NotFound("STUDENT_NOT_FOUND", "Aluno não encontrado.");
        }

        if (!CanAccessLgpdStudent(tenantContext.Role, userId, student))
        {
            return ServiceResult.Forbidden("Você não tem permissão para excluir os dados deste titular.");
        }

        return await AnonymizeStudentAsync(
            academyId,
            studentId,
            performedByRole: tenantContext.Role ?? UserRole.Member.ToString(),
            isAutoPurge: false,
            ct);
    }

    public async Task<ServiceResult<LgpdExportDto>> RequestExportStudentAsync(
        Guid studentId,
        CancellationToken ct = default)
    {
        if (tenantContext.AcademyId is not Guid academyId || tenantContext.UserId is not Guid userId)
        {
            return ServiceResult<LgpdExportDto>.Forbidden();
        }

        var student = await studentRepository.GetByIdNoTrackingAsync(studentId, ct);
        if (student is null)
        {
            return ServiceResult<LgpdExportDto>.NotFound("STUDENT_NOT_FOUND", "Aluno não encontrado.");
        }

        if (!CanAccessLgpdStudent(tenantContext.Role, userId, student))
        {
            return ServiceResult<LgpdExportDto>.Forbidden(
                "Você não tem permissão para exportar os dados deste titular.");
        }

        var exportDto = await ExportStudentDataAsync(
            academyId,
            studentId,
            performedByRole: tenantContext.Role ?? UserRole.Member.ToString(),
            ct);

        if (exportDto is null)
        {
            return ServiceResult<LgpdExportDto>.NotFound("STUDENT_NOT_FOUND", "Aluno não encontrado.");
        }

        return ServiceResult<LgpdExportDto>.Ok(exportDto);
    }

    public async Task<ServiceResult> AnonymizeStudentAsync(
        Guid academyId,
        Guid studentId,
        string performedByRole,
        bool isAutoPurge = false,
        CancellationToken ct = default)
    {
        var student = await studentRepository.GetByIdAndAcademyForAnonymizationIgnoreFiltersAsync(
            academyId,
            studentId,
            ct);

        if (student is null)
        {
            return ServiceResult.NotFound("STUDENT_NOT_FOUND", "Aluno não encontrado.");
        }

        if (student.Status == StudentStatus.Anonymized)
        {
            return ServiceResult.Conflict(
                "ALREADY_ANONYMIZED",
                "Os dados deste titular já foram anonimizados.");
        }

        if (student.Status != StudentStatus.Inactive)
        {
            return ServiceResult.Conflict(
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
            .Where(k => IsAcademyScopedStorageKey(k, academyId))
            .Select(k => k!)
            .Distinct(StringComparer.Ordinal)
            .ToList();

        // Purge sensitive health data (PAR-Q + comorbidities)
        if (student.ParqForms.Count > 0)
        {
            studentRepository.RemoveParqForms(student.ParqForms);
        }

        if (student.ComorbidityFlags.Count > 0)
        {
            comorbidityRepository.RemoveRange(student.ComorbidityFlags);
        }

        // Track linked user IDs before detaching from Student
        var studentUserId = student.UserId;
        var guardianUserId = student.GuardianUserId;

        // Anonymize PII fields on Student
        student.Status = StudentStatus.Anonymized;
        student.UserId = null;
        student.GuardianUserId = null;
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

        // Deactivate and anonymize Member users only when no other non-anonymized students reference them
        if (studentUserId is Guid suid)
        {
            await TryAnonymizeMemberUserAsync(academyId, suid, student.Id, utcNow, storageKeysToDelete, ct);
        }

        if (guardianUserId is Guid guid && guid != studentUserId)
        {
            await TryAnonymizeMemberUserAsync(academyId, guid, student.Id, utcNow, storageKeysToDelete, ct);
        }

        // Write strictly PII-free LGPD audit trail
        var safeRole = string.IsNullOrWhiteSpace(performedByRole) ? "System" : performedByRole.Trim();

        auditLogRepository.AddRange(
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

        // Cancel any remaining Active/Paused subscriptions and Pending invoices (best-effort gateway cancel)
        var openSubscriptions = await subscriptionRepository.ListActiveOrPausedByStudentIdIgnoreFiltersAsync(
            studentId,
            ct);
        foreach (var subscription in openSubscriptions)
        {
            if (subscription.Status == SubscriptionStatus.Active
                && !string.IsNullOrWhiteSpace(subscription.ExternalSubscriptionId))
            {
                try
                {
                    await paymentGateway.CancelSubscriptionAsync(subscription.ExternalSubscriptionId, ct);
                }
                catch (Exception) when (!ct.IsCancellationRequested)
                {
                    // Best-effort gateway cancel during LGPD erasure.
                }
            }

            subscription.Status = SubscriptionStatus.Canceled;
        }

        var pendingInvoices = await invoiceRepository.ListPendingByStudentIdIgnoreFiltersAsync(studentId, ct);
        foreach (var invoice in pendingInvoices)
        {
            if (!string.IsNullOrWhiteSpace(invoice.ExternalChargeId))
            {
                try
                {
                    await paymentGateway.CancelChargeAsync(invoice.ExternalChargeId, ct);
                }
                catch (Exception) when (!ct.IsCancellationRequested)
                {
                    // Best-effort gateway cancel during LGPD erasure.
                }
            }

            invoice.Status = InvoiceStatus.Canceled;
            invoice.CanceledReason = "Exclusão LGPD";
        }

        await unitOfWork.SaveChangesAsync(ct);

        // Redact recipient phone PII on historical notification logs for this student
        await notificationLogRepository.RedactRecipientPhoneByStudentIdIgnoreFiltersAsync(studentId, ct);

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

        return ServiceResult.NoContent();
    }

    public async Task<int> RunRetentionPurgeAsync(
        DateTime utcNow,
        CancellationToken ct = default)
    {
        var expiredStudents = await studentRepository.ListExpiredInactiveIdsIgnoreFiltersAsync(utcNow, ct);

        var purgedCount = 0;
        foreach (var (studentId, academyId) in expiredStudents)
        {
            var result = await AnonymizeStudentAsync(
                academyId,
                studentId,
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
        var student = await studentRepository.GetByIdAndAcademyForExportIgnoreFiltersAsync(
            academyId,
            studentId,
            ct);

        if (student is null)
        {
            return null;
        }

        var utcNow = DateTime.UtcNow;
        var safeRole = string.IsNullOrWhiteSpace(performedByRole) ? "Member" : performedByRole.Trim();

        auditLogRepository.Add(new LgpdAuditLog
        {
            AcademyId = academyId,
            SubjectStudentId = student.Id,
            Action = LgpdAuditAction.ExportRequested,
            PerformedByRole = safeRole,
            ExecutedAtUtc = utcNow
        });

        await unitOfWork.SaveChangesAsync(ct);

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

    private async Task TryAnonymizeMemberUserAsync(
        Guid academyId,
        Guid userId,
        Guid currentStudentId,
        DateTime utcNow,
        List<string> storageKeysToDelete,
        CancellationToken ct)
    {
        var user = await userRepository.GetByIdAndAcademyAsync(userId, academyId, ct);
        if (user is null || user.Role != UserRole.Member)
        {
            return;
        }

        var hasOtherNonAnonymizedLinks = await studentRepository.HasOtherNonAnonymizedLinksIgnoreFiltersAsync(
            userId,
            currentStudentId,
            ct);

        if (hasOtherNonAnonymizedLinks)
        {
            return;
        }

        if (IsAcademyScopedStorageKey(user.AvatarUrl, academyId)
            && !storageKeysToDelete.Contains(user.AvatarUrl!, StringComparer.Ordinal))
        {
            storageKeysToDelete.Add(user.AvatarUrl!);
        }

        user.IsActive = false;
        user.FullName = AnonymizedDisplayName;
        user.Email = $"anonymized-{user.Id:N}@anonymized.local";
        user.Cpf = null;
        user.Rg = null;
        user.PhoneWhatsapp = null;
        user.AvatarUrl = null;

        var activeTokens = await refreshTokenRepository.GetActiveByUserIdAsync(userId, ct);
        foreach (var token in activeTokens)
        {
            token.RevokedAtUtc = utcNow;
        }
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

    public static bool IsAcademyScopedStorageKey(string? value, Guid academyId)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return false;
        }

        var trimmed = value.Trim();
        if (trimmed.StartsWith("http://", StringComparison.OrdinalIgnoreCase)
            || trimmed.StartsWith("https://", StringComparison.OrdinalIgnoreCase)
            || trimmed.StartsWith('/')
            || trimmed.StartsWith('\\')
            || trimmed.Contains("..", StringComparison.Ordinal))
        {
            return false;
        }

        var normalized = trimmed.Replace('\\', '/');
        var segments = normalized.Split('/', StringSplitOptions.RemoveEmptyEntries);
        if (segments.Length < 3)
        {
            return false;
        }

        var category = segments[0];
        var isKnownCategory = string.Equals(category, "signatures", StringComparison.OrdinalIgnoreCase)
            || string.Equals(category, "medical-certificates", StringComparison.OrdinalIgnoreCase)
            || string.Equals(category, "avatars", StringComparison.OrdinalIgnoreCase);

        if (!isKnownCategory)
        {
            return false;
        }

        var tenantSegment = segments[1];
        return string.Equals(tenantSegment, academyId.ToString("N"), StringComparison.OrdinalIgnoreCase)
            || string.Equals(tenantSegment, academyId.ToString("D"), StringComparison.OrdinalIgnoreCase);
    }
}
