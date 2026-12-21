using DojoMaster.Domain.Entities;
using DojoMaster.Domain.Enums;
using DojoMaster.Domain.Rules;
using DojoMaster.Services.Abstractions;
using DojoMaster.Services.Abstractions.Repositories;
using DojoMaster.Services.Common;
using DojoMaster.Services.DTOs;

namespace DojoMaster.Services.Services;

public interface IEnrollmentService
{
    Task<ServiceResult<StudentDetailDto>> EnrollAsync(
        Guid academyId,
        EnrollStudentRequest request,
        string? clientIp,
        bool isPublicEnrollment = false,
        CancellationToken ct = default);

    Task<ServiceResult<StudentDetailDto>> EnrollPublicBySlugAsync(
        string slug,
        EnrollStudentRequest request,
        string? clientIp,
        CancellationToken ct = default);

    Task<ServiceResult<StudentDetailDto>> EnrollByAdminAsync(
        EnrollStudentRequest request,
        string? clientIp,
        CancellationToken ct = default);
}

public sealed class EnrollmentService(
    ITenantContext tenantContext,
    IAcademyRepository academyRepository,
    IUserRepository userRepository,
    IModalityRepository modalityRepository,
    ITeacherRepository teacherRepository,
    IStudentRepository studentRepository,
    ILgpdAuditLogRepository auditLogRepository,
    IUnitOfWork unitOfWork,
    IFileStorage fileStorage) : IEnrollmentService
{
    private sealed record MemberUserResolution(User? User, ServiceResult<StudentDetailDto>? Error);

    public const int MaxSignatureBytes = 2 * 1024 * 1024; // 2 MB
    private static readonly int MaxSignatureBase64Length = ((MaxSignatureBytes + 2) / 3) * 4;

    public async Task<ServiceResult<StudentDetailDto>> EnrollPublicBySlugAsync(
        string slug,
        EnrollStudentRequest request,
        string? clientIp,
        CancellationToken ct = default)
    {
        var normalizedSlug = slug.Trim().ToLowerInvariant();
        var academy = await academyRepository.GetBySlugIgnoreFiltersNoTrackingAsync(normalizedSlug, ct);
        if (academy is null)
        {
            return ServiceResult<StudentDetailDto>.NotFound(
                "ACADEMY_NOT_FOUND",
                "Academia não encontrada.");
        }

        return await EnrollAsync(academy.Id, request, clientIp, isPublicEnrollment: true, ct);
    }

    public async Task<ServiceResult<StudentDetailDto>> EnrollByAdminAsync(
        EnrollStudentRequest request,
        string? clientIp,
        CancellationToken ct = default)
    {
        if (tenantContext.AcademyId is not Guid academyId)
        {
            return ServiceResult<StudentDetailDto>.Forbidden();
        }

        return await EnrollAsync(academyId, request, clientIp, isPublicEnrollment: false, ct);
    }

    public async Task<ServiceResult<StudentDetailDto>> EnrollAsync(
        Guid academyId,
        EnrollStudentRequest request,
        string? clientIp,
        bool isPublicEnrollment = false,
        CancellationToken ct = default)
    {
        var fullName = request.FullName?.Trim();
        if (string.IsNullOrWhiteSpace(fullName))
        {
            return ServiceResult<StudentDetailDto>.BadRequest(
                "INVALID_REQUEST",
                "Nome completo do aluno é obrigatório.");
        }

        if (isPublicEnrollment && request.LegacyPaperSigned)
        {
            return ServiceResult<StudentDetailDto>.BadRequest(
                "LEGACY_PAPER_NOT_ALLOWED_PUBLIC",
                "Matrícula legada em papel só pode ser registrada por um administrador.");
        }

        var nowUtc = DateTime.UtcNow;
        var today = DateOnly.FromDateTime(nowUtc);
        var age = AvatarResolver.CalculateAge(request.BirthDate, today);
        var isMinor = age < 18;

        if (isMinor)
        {
            var g = request.Guardian;
            if (g is null
                || string.IsNullOrWhiteSpace(g.FullName)
                || string.IsNullOrWhiteSpace(g.Email)
                || string.IsNullOrWhiteSpace(g.Cpf)
                || string.IsNullOrWhiteSpace(g.Rg)
                || string.IsNullOrWhiteSpace(g.PhoneWhatsapp))
            {
                return ServiceResult<StudentDetailDto>.BadRequest(
                    "MINOR_GUARDIAN_REQUIRED",
                    "Dados completos do responsável legal são obrigatórios para alunos menores de 18 anos.");
            }
        }

        if (!request.LegacyPaperSigned)
        {
            if (!request.WaiverAccepted)
            {
                return ServiceResult<StudentDetailDto>.BadRequest(
                    "WAIVER_ACCEPTANCE_REQUIRED",
                    "É obrigatório aceitar o termo de responsabilidade.");
            }

            if (!request.LgpdConsentAccepted)
            {
                return ServiceResult<StudentDetailDto>.BadRequest(
                    "LGPD_CONSENT_REQUIRED",
                    "É obrigatório aceitar o termo de consentimento LGPD.");
            }
        }

        var normalizedStudentCpf = NormalizeCpf(request.Cpf);
        var normalizedStudentEmail = NormalizeEmail(request.Email);

        if (normalizedStudentCpf is not null)
        {
            var duplicateCpf = await studentRepository.ExistsByAcademyAndCpfIgnoreFiltersAsync(
                academyId,
                normalizedStudentCpf,
                ct);

            if (duplicateCpf)
            {
                return ServiceResult<StudentDetailDto>.Conflict(
                    "DUPLICATE_CPF",
                    "Já existe um aluno cadastrado com este CPF nesta academia.");
            }
        }

        var distinctModalityIds = (request.ModalityIds ?? [])
            .Distinct()
            .ToList();

        if (distinctModalityIds.Count > 0)
        {
            var validModalityCount = await modalityRepository.CountByAcademyAndIdsIgnoreFiltersAsync(
                academyId,
                distinctModalityIds,
                ct);

            if (validModalityCount != distinctModalityIds.Count)
            {
                return ServiceResult<StudentDetailDto>.BadRequest(
                    "INVALID_MODALITY",
                    "Uma ou mais modalidades informadas são inválidas.");
            }
        }

        var distinctTeacherIds = (request.TeacherIds ?? [])
            .Distinct()
            .ToList();

        if (distinctTeacherIds.Count > 0)
        {
            var validTeacherCount = await teacherRepository.CountByAcademyAndIdsIgnoreFiltersAsync(
                academyId,
                distinctTeacherIds,
                ct);

            if (validTeacherCount != distinctTeacherIds.Count)
            {
                return ServiceResult<StudentDetailDto>.BadRequest(
                    "INVALID_TEACHER",
                    "Um ou mais professores informados são inválidos.");
            }
        }

        Guid? userId = null;
        Guid? guardianUserId = null;

        if (isMinor)
        {
            var guardian = request.Guardian!;
            var guardianResolution = await FindOrCreateMemberUserAsync(
                academyId,
                guardian.FullName.Trim(),
                NormalizeEmail(guardian.Email)!,
                NormalizeCpf(guardian.Cpf),
                guardian.Rg?.Trim(),
                guardian.PhoneWhatsapp?.Trim(),
                guardian.Password,
                createIfMissing: true,
                isPublicEnrollment,
                isAdultStudent: false,
                ct);

            if (guardianResolution.Error is not null)
            {
                return guardianResolution.Error;
            }

            guardianUserId = guardianResolution.User!.Id;
        }
        else if (normalizedStudentEmail is not null || normalizedStudentCpf is not null)
        {
            var canCreate = normalizedStudentEmail is not null && !string.IsNullOrWhiteSpace(request.Password);
            var adultResolution = await FindOrCreateMemberUserAsync(
                academyId,
                fullName,
                normalizedStudentEmail,
                normalizedStudentCpf,
                rg: null,
                phoneWhatsapp: request.Phone?.Trim(),
                password: request.Password,
                createIfMissing: canCreate,
                isPublicEnrollment,
                isAdultStudent: true,
                ct);

            if (adultResolution.Error is not null)
            {
                return adultResolution.Error;
            }

            userId = adultResolution.User?.Id;
        }

        var studentId = Guid.NewGuid();
        byte[]? studentSignatureBytes = null;
        byte[]? guardianSignatureBytes = null;

        if (!string.IsNullOrWhiteSpace(request.WaiverStudentSignatureBase64))
        {
            if (!TryDecodeSignature(request.WaiverStudentSignatureBase64, out studentSignatureBytes))
            {
                return ServiceResult<StudentDetailDto>.BadRequest(
                    "INVALID_SIGNATURE",
                    "Assinatura do aluno inválida ou excede o tamanho máximo de 2 MB.");
            }
        }

        if (!string.IsNullOrWhiteSpace(request.WaiverGuardianSignatureBase64))
        {
            if (!TryDecodeSignature(request.WaiverGuardianSignatureBase64, out guardianSignatureBytes))
            {
                return ServiceResult<StudentDetailDto>.BadRequest(
                    "INVALID_SIGNATURE",
                    "Assinatura do responsável inválida ou excede o tamanho máximo de 2 MB.");
            }
        }

        var savedStorageKeys = new List<string>();
        string? studentSignatureUrl = null;
        string? guardianSignatureUrl = null;

        try
        {
            var signatureFolder = $"signatures/{academyId:N}";

            if (studentSignatureBytes is not null)
            {
                await using var stream = new MemoryStream(studentSignatureBytes);
                studentSignatureUrl = await fileStorage.SaveStreamAsync(
                    signatureFolder,
                    $"student-{studentId:N}",
                    stream,
                    "image/png",
                    ct);
                savedStorageKeys.Add(studentSignatureUrl);
            }

            if (guardianSignatureBytes is not null)
            {
                await using var stream = new MemoryStream(guardianSignatureBytes);
                guardianSignatureUrl = await fileStorage.SaveStreamAsync(
                    signatureFolder,
                    $"guardian-{studentId:N}",
                    stream,
                    "image/png",
                    ct);
                savedStorageKeys.Add(guardianSignatureUrl);
            }

            var parqInput = request.Parq ?? new ParqInput(false, false, false, false, false, false, false, false);
            var hasPositiveParq =
                parqInput.Q1HeartBp
                || parqInput.Q2ChestPain
                || parqInput.Q3Dizziness
                || parqInput.Q4BoneJoint
                || parqInput.Q5ContinuousMedication
                || parqInput.Q6HeartBpTreatment
                || parqInput.Q7SurgeryOrTreatment
                || parqInput.Q8OtherReason;

            var student = new Student
            {
                Id = studentId,
                AcademyId = academyId,
                UserId = userId,
                GuardianUserId = guardianUserId,
                FullName = fullName,
                Cpf = normalizedStudentCpf,
                BirthDate = request.BirthDate,
                Sex = request.Sex,
                AvatarUrl = string.IsNullOrWhiteSpace(request.AvatarUrl) ? null : request.AvatarUrl.Trim(),
                AddressJson = string.IsNullOrWhiteSpace(request.AddressJson) ? null : request.AddressJson.Trim(),
                Email = normalizedStudentEmail,
                Phone = string.IsNullOrWhiteSpace(request.Phone) ? null : request.Phone.Trim(),
                EnrollmentDate = request.EnrollmentDate ?? today,
                PlanType = request.PlanType,
                PaymentMethod = request.PaymentMethod,
                OtherModalityName = string.IsNullOrWhiteSpace(request.OtherModalityName) ? null : request.OtherModalityName.Trim(),
                Status = StudentStatus.Active,
                LgpdConsentAcceptedAtUtc = request.LgpdConsentAccepted ? nowUtc : null,
                LgpdConsentVersion = request.LgpdConsentAccepted
                    ? (string.IsNullOrWhiteSpace(request.LgpdConsentVersion) ? "v1.0" : request.LgpdConsentVersion.Trim())
                    : null,
                MedicalCertificateStatus = hasPositiveParq
                    ? MedicalCertificateStatus.PendingUpload
                    : MedicalCertificateStatus.NotRequired,
                LegacyPaperSigned = request.LegacyPaperSigned,
                WaiverAcceptedAtUtc = request.WaiverAccepted ? nowUtc : null,
                WaiverIp = request.WaiverAccepted ? clientIp : null,
                WaiverStudentSignatureUrl = studentSignatureUrl,
                WaiverGuardianSignatureUrl = guardianSignatureUrl,
                CreatedAtUtc = nowUtc
            };

            var parqForm = new ParqForm
            {
                AcademyId = academyId,
                StudentId = student.Id,
                Q1HeartBp = parqInput.Q1HeartBp,
                Q2ChestPain = parqInput.Q2ChestPain,
                Q3Dizziness = parqInput.Q3Dizziness,
                Q4BoneJoint = parqInput.Q4BoneJoint,
                Q5ContinuousMedication = parqInput.Q5ContinuousMedication,
                Q6HeartBpTreatment = parqInput.Q6HeartBpTreatment,
                Q7SurgeryOrTreatment = parqInput.Q7SurgeryOrTreatment,
                Q8OtherReason = parqInput.Q8OtherReason,
                HasPositiveAnswer = hasPositiveParq,
                Location = string.IsNullOrWhiteSpace(parqInput.Location) ? null : parqInput.Location.Trim(),
                SignedAtUtc = nowUtc
            };

            student.ParqForms.Add(parqForm);

            foreach (var modalityId in distinctModalityIds)
            {
                student.StudentModalities.Add(new StudentModality
                {
                    StudentId = student.Id,
                    ModalityId = modalityId
                });
            }

            foreach (var teacherId in distinctTeacherIds)
            {
                student.StudentTeachers.Add(new StudentTeacher
                {
                    StudentId = student.Id,
                    TeacherId = teacherId
                });
            }

            studentRepository.Add(student);

            if (request.LgpdConsentAccepted)
            {
                auditLogRepository.Add(new LgpdAuditLog
                {
                    AcademyId = academyId,
                    SubjectStudentId = student.Id,
                    Action = LgpdAuditAction.ConsentGranted,
                    PerformedByRole = isPublicEnrollment ? "Member" : "Admin",
                    ExecutedAtUtc = nowUtc
                });
            }

            await unitOfWork.SaveChangesAsync(ct);

            var dto = ToDetailDto(student, today);
            return ServiceResult<StudentDetailDto>.Created(dto, $"/api/students/{student.Id}");
        }
        catch
        {
            foreach (var key in savedStorageKeys)
            {
                try
                {
                    await fileStorage.DeleteAsync(key, CancellationToken.None);
                }
                catch
                {
                    // Best-effort orphan cleanup; preserve original exception.
                }
            }

            throw;
        }
    }

    private static bool TryDecodeSignature(string base64Content, out byte[]? bytes)
    {
        bytes = null;
        var raw = base64Content.Trim();
        var commaIndex = raw.IndexOf(',');
        if (commaIndex >= 0)
        {
            raw = raw[(commaIndex + 1)..];
        }

        if (raw.Length == 0 || raw.Length > MaxSignatureBase64Length)
        {
            return false;
        }

        try
        {
            var decoded = Convert.FromBase64String(raw);
            if (decoded.Length == 0 || decoded.Length > MaxSignatureBytes)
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

    private async Task<MemberUserResolution> FindOrCreateMemberUserAsync(
        Guid academyId,
        string? fullName,
        string? normalizedEmail,
        string? normalizedCpf,
        string? rg,
        string? phoneWhatsapp,
        string? password,
        bool createIfMissing,
        bool isPublicEnrollment,
        bool isAdultStudent,
        CancellationToken ct)
    {
        var matchedUsers = normalizedEmail is not null || normalizedCpf is not null
            ? await userRepository.FindByEmailOrCpfIgnoreFiltersAsync(academyId, normalizedEmail, normalizedCpf, ct)
            : [];

        if (matchedUsers.Count > 1)
        {
            return new MemberUserResolution(
                null,
                ServiceResult<StudentDetailDto>.Conflict(
                    "ACCOUNT_CONFLICT",
                    "E-mail e CPF pertencem a contas diferentes nesta academia."));
        }

        var existing = matchedUsers.FirstOrDefault();
        if (existing is not null)
        {
            if (isPublicEnrollment)
            {
                if (existing.Role != UserRole.Member || !existing.IsActive)
                {
                    return new MemberUserResolution(
                        null,
                        ServiceResult<StudentDetailDto>.Conflict(
                            "ACCOUNT_CONFLICT",
                            "Esta conta não pode ser vinculada através da matrícula pública."));
                }

                if (string.IsNullOrWhiteSpace(password)
                    || !BCrypt.Net.BCrypt.Verify(password, existing.PasswordHash))
                {
                    return new MemberUserResolution(
                        null,
                        ServiceResult<StudentDetailDto>.Unauthorized(
                            "INVALID_CREDENTIALS",
                            "Credenciais inválidas para vincular à conta existente."));
                }

                if (existing.Cpf is not null
                    && normalizedCpf is not null
                    && !string.Equals(existing.Cpf, normalizedCpf, StringComparison.Ordinal))
                {
                    return new MemberUserResolution(
                        null,
                        ServiceResult<StudentDetailDto>.Conflict(
                            "ACCOUNT_CONFLICT",
                            "O CPF informado diverge do CPF cadastrado para esta conta."));
                }
            }

            if (isAdultStudent)
            {
                if (existing.Cpf is not null
                    && normalizedCpf is not null
                    && !string.Equals(existing.Cpf, normalizedCpf, StringComparison.Ordinal))
                {
                    return new MemberUserResolution(
                        null,
                        ServiceResult<StudentDetailDto>.Conflict(
                            "ACCOUNT_CONFLICT",
                            "O CPF informado diverge do CPF cadastrado para este usuário."));
                }

                var alreadyOwnsAdultProfile = await studentRepository
                    .ExistsNonAnonymizedByAcademyAndUserIdIgnoreFiltersAsync(academyId, existing.Id, ct);

                if (alreadyOwnsAdultProfile)
                {
                    return new MemberUserResolution(
                        null,
                        ServiceResult<StudentDetailDto>.Conflict(
                            "ACCOUNT_CONFLICT",
                            "Este usuário já possui um perfil de aluno cadastrado nesta academia."));
                }
            }

            if (string.IsNullOrWhiteSpace(existing.FullName) && !string.IsNullOrWhiteSpace(fullName))
            {
                existing.FullName = fullName.Trim();
            }

            if (existing.Cpf is null && normalizedCpf is not null)
            {
                existing.Cpf = normalizedCpf;
            }

            if (existing.Rg is null && !string.IsNullOrWhiteSpace(rg))
            {
                existing.Rg = rg;
            }

            if (existing.PhoneWhatsapp is null && !string.IsNullOrWhiteSpace(phoneWhatsapp))
            {
                existing.PhoneWhatsapp = phoneWhatsapp;
            }

            return new MemberUserResolution(existing, null);
        }

        if (!createIfMissing || normalizedEmail is null)
        {
            return new MemberUserResolution(null, null);
        }

        var rawPassword = string.IsNullOrWhiteSpace(password)
            ? Guid.NewGuid().ToString("N")
            : password;

        var newUser = new User
        {
            AcademyId = academyId,
            FullName = string.IsNullOrWhiteSpace(fullName) ? null : fullName.Trim(),
            Email = normalizedEmail,
            Cpf = normalizedCpf,
            Rg = string.IsNullOrWhiteSpace(rg) ? null : rg,
            PhoneWhatsapp = string.IsNullOrWhiteSpace(phoneWhatsapp) ? null : phoneWhatsapp,
            PasswordHash = BCrypt.Net.BCrypt.HashPassword(rawPassword),
            Role = UserRole.Member,
            IsActive = true
        };

        userRepository.Add(newUser);
        return new MemberUserResolution(newUser, null);
    }

    public static StudentDetailDto ToDetailDto(
        Student student,
        DateOnly today,
        IFileStorage? fileStorage = null)
    {
        var latestParq = student.ParqForms
            .OrderByDescending(p => p.SignedAtUtc)
            .Select(p => new ParqFormDto(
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
            .FirstOrDefault();

        var resolvedAvatar = AvatarResolver.Resolve(
            student.AvatarUrl,
            student.Sex,
            student.BirthDate,
            today,
            isAnonymized: student.Status == StudentStatus.Anonymized);

        var presignedCertUrl = !string.IsNullOrWhiteSpace(student.MedicalCertificateUrl) && fileStorage is not null
            ? fileStorage.GetPresignedUrl(student.MedicalCertificateUrl, TimeSpan.FromMinutes(15))
            : null;

        var modalities = student.StudentModalities
            .Where(sm => sm.Modality is not null)
            .Select(sm => new StudentModalitySummaryDto(sm.ModalityId, sm.Modality!.Name))
            .OrderBy(m => m.Name)
            .ToList();

        var teachers = student.StudentTeachers
            .Where(st => st.Teacher is not null)
            .Select(st => new StudentTeacherSummaryDto(st.TeacherId, st.Teacher!.FullName))
            .OrderBy(t => t.FullName)
            .ToList();

        var activeComorbidities = student.ComorbidityFlags
            .Where(c => c.IsActive)
            .OrderByDescending(c => c.Severity)
            .ThenByDescending(c => c.CreatedAtUtc)
            .Select(ComorbidityService.ToDto)
            .ToList();

        return new StudentDetailDto(
            student.Id,
            student.AcademyId,
            student.UserId,
            student.GuardianUserId,
            student.FullName,
            student.Cpf,
            student.BirthDate,
            student.Sex,
            student.AvatarUrl,
            resolvedAvatar,
            student.AddressJson,
            student.Email,
            student.Phone,
            student.EnrollmentDate,
            student.PlanType,
            student.PaymentMethod,
            student.OtherModalityName,
            student.Status,
            student.MedicalCertificateStatus,
            student.MedicalCertificateUrl,
            student.MedicalCertificateValidUntil,
            student.LegacyPaperSigned,
            student.WaiverAcceptedAtUtc,
            student.WaiverIp,
            student.WaiverStudentSignatureUrl,
            student.WaiverGuardianSignatureUrl,
            student.LgpdConsentAcceptedAtUtc,
            student.LgpdConsentVersion,
            latestParq,
            student.StudentModalities.Select(sm => sm.ModalityId).ToList(),
            student.StudentTeachers.Select(st => st.TeacherId).ToList(),
            presignedCertUrl,
            modalities,
            teachers,
            activeComorbidities,
            IsExempt: student.IsExempt);
    }

    public static string? NormalizeEmail(string? email) =>
        string.IsNullOrWhiteSpace(email) ? null : email.Trim().ToLowerInvariant();

    public static string? NormalizeCpf(string? cpf)
    {
        if (string.IsNullOrWhiteSpace(cpf))
        {
            return null;
        }

        var digits = new string(cpf.Where(char.IsDigit).ToArray());
        return string.IsNullOrEmpty(digits) ? null : digits;
    }
}
