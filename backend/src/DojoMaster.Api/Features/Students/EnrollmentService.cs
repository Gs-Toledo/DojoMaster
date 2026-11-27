using DojoMaster.Api.Common;
using DojoMaster.Api.Common.Storage;
using DojoMaster.Api.Data;
using DojoMaster.Api.Data.Entities;
using DojoMaster.Api.Features.Comorbidities;
using Microsoft.EntityFrameworkCore;

namespace DojoMaster.Api.Features.Students;

public sealed record GuardianInput(
    string FullName,
    string? Rg,
    string? Cpf,
    string Email,
    string? PhoneWhatsapp,
    string? Password = null);

public sealed record ParqInput(
    bool Q1HeartBp,
    bool Q2ChestPain,
    bool Q3Dizziness,
    bool Q4BoneJoint,
    bool Q5ContinuousMedication,
    bool Q6HeartBpTreatment,
    bool Q7SurgeryOrTreatment,
    bool Q8OtherReason,
    string? Location = null);

public sealed record EnrollStudentRequest(
    string FullName,
    string? Cpf,
    DateOnly BirthDate,
    Sex Sex,
    string? AvatarUrl,
    string? AddressJson,
    string? Email,
    string? Phone,
    string? Password,
    DateOnly? EnrollmentDate,
    PlanType PlanType,
    PaymentMethodPreference PaymentMethod,
    IReadOnlyList<Guid>? ModalityIds,
    string? OtherModalityName,
    IReadOnlyList<Guid>? TeacherIds,
    GuardianInput? Guardian,
    ParqInput? Parq,
    bool LegacyPaperSigned,
    bool WaiverAccepted,
    string? WaiverStudentSignatureBase64,
    string? WaiverGuardianSignatureBase64,
    bool LgpdConsentAccepted,
    string? LgpdConsentVersion);

public sealed record ParqFormDto(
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

public sealed record StudentModalitySummaryDto(Guid Id, string Name);

public sealed record StudentTeacherSummaryDto(Guid Id, string FullName);

public sealed record StudentDetailDto(
    Guid Id,
    Guid AcademyId,
    Guid? UserId,
    Guid? GuardianUserId,
    string FullName,
    string? Cpf,
    DateOnly BirthDate,
    Sex Sex,
    string? AvatarUrl,
    string ResolvedAvatarUrl,
    string? AddressJson,
    string? Email,
    string? Phone,
    DateOnly EnrollmentDate,
    PlanType PlanType,
    PaymentMethodPreference PaymentMethod,
    string? OtherModalityName,
    StudentStatus Status,
    MedicalCertificateStatus MedicalCertificateStatus,
    string? MedicalCertificateUrl,
    DateOnly? MedicalCertificateValidUntil,
    bool LegacyPaperSigned,
    DateTime? WaiverAcceptedAtUtc,
    string? WaiverIp,
    string? WaiverStudentSignatureUrl,
    string? WaiverGuardianSignatureUrl,
    DateTime? LgpdConsentAcceptedAtUtc,
    string? LgpdConsentVersion,
    ParqFormDto? LatestParq,
    IReadOnlyList<Guid> ModalityIds,
    IReadOnlyList<Guid> TeacherIds,
    string? MedicalCertificatePresignedUrl = null,
    IReadOnlyList<StudentModalitySummaryDto>? Modalities = null,
    IReadOnlyList<StudentTeacherSummaryDto>? Teachers = null,
    IReadOnlyList<ComorbidityFlagDto>? ComorbidityFlags = null);

public sealed record EnrollmentServiceResult(
    bool IsSuccess,
    int StatusCode,
    StudentDetailDto? Student,
    ApiError? Error)
{
    public static EnrollmentServiceResult Ok(StudentDetailDto student) =>
        new(true, StatusCodes.Status201Created, student, null);

    public static EnrollmentServiceResult Fail(int statusCode, string errorCode, string message) =>
        new(false, statusCode, null, new ApiError(errorCode, message));
}

public interface IEnrollmentService
{
    Task<EnrollmentServiceResult> EnrollAsync(
        Guid academyId,
        EnrollStudentRequest request,
        string? clientIp,
        bool isPublicEnrollment = false,
        CancellationToken ct = default);
}

public sealed class EnrollmentService(
    AppDbContext db,
    IFileStorage fileStorage) : IEnrollmentService
{
    private sealed record MemberUserResolution(User? User, EnrollmentServiceResult? Error);

    public const int MaxSignatureBytes = 2 * 1024 * 1024; // 2 MB
    private static readonly int MaxSignatureBase64Length = ((MaxSignatureBytes + 2) / 3) * 4;

    public async Task<EnrollmentServiceResult> EnrollAsync(
        Guid academyId,
        EnrollStudentRequest request,
        string? clientIp,
        bool isPublicEnrollment = false,
        CancellationToken ct = default)
    {
        var fullName = request.FullName?.Trim();
        if (string.IsNullOrWhiteSpace(fullName))
        {
            return EnrollmentServiceResult.Fail(
                StatusCodes.Status400BadRequest,
                "INVALID_REQUEST",
                "Nome completo do aluno é obrigatório.");
        }

        if (isPublicEnrollment && request.LegacyPaperSigned)
        {
            return EnrollmentServiceResult.Fail(
                StatusCodes.Status400BadRequest,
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
                return EnrollmentServiceResult.Fail(
                    StatusCodes.Status400BadRequest,
                    "MINOR_GUARDIAN_REQUIRED",
                    "Dados completos do responsável legal são obrigatórios para alunos menores de 18 anos.");
            }
        }

        if (!request.LegacyPaperSigned)
        {
            if (!request.WaiverAccepted)
            {
                return EnrollmentServiceResult.Fail(
                    StatusCodes.Status400BadRequest,
                    "WAIVER_ACCEPTANCE_REQUIRED",
                    "É obrigatório aceitar o termo de responsabilidade.");
            }

            if (!request.LgpdConsentAccepted)
            {
                return EnrollmentServiceResult.Fail(
                    StatusCodes.Status400BadRequest,
                    "LGPD_CONSENT_REQUIRED",
                    "É obrigatório aceitar o termo de consentimento LGPD.");
            }
        }

        var normalizedStudentCpf = NormalizeCpf(request.Cpf);
        var normalizedStudentEmail = NormalizeEmail(request.Email);

        if (normalizedStudentCpf is not null)
        {
            var duplicateCpf = await db.Students
                .IgnoreQueryFilters()
                .AnyAsync(s => s.AcademyId == academyId && s.Cpf == normalizedStudentCpf, ct);

            if (duplicateCpf)
            {
                return EnrollmentServiceResult.Fail(
                    StatusCodes.Status409Conflict,
                    "DUPLICATE_CPF",
                    "Já existe um aluno cadastrado com este CPF nesta academia.");
            }
        }

        var distinctModalityIds = (request.ModalityIds ?? [])
            .Distinct()
            .ToList();

        if (distinctModalityIds.Count > 0)
        {
            var validModalityCount = await db.Modalities
                .IgnoreQueryFilters()
                .CountAsync(m => m.AcademyId == academyId && distinctModalityIds.Contains(m.Id), ct);

            if (validModalityCount != distinctModalityIds.Count)
            {
                return EnrollmentServiceResult.Fail(
                    StatusCodes.Status400BadRequest,
                    "INVALID_MODALITY",
                    "Uma ou mais modalidades informadas são inválidas.");
            }
        }

        var distinctTeacherIds = (request.TeacherIds ?? [])
            .Distinct()
            .ToList();

        if (distinctTeacherIds.Count > 0)
        {
            var validTeacherCount = await db.Teachers
                .IgnoreQueryFilters()
                .CountAsync(t => t.AcademyId == academyId && distinctTeacherIds.Contains(t.Id), ct);

            if (validTeacherCount != distinctTeacherIds.Count)
            {
                return EnrollmentServiceResult.Fail(
                    StatusCodes.Status400BadRequest,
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
                return EnrollmentServiceResult.Fail(
                    StatusCodes.Status400BadRequest,
                    "INVALID_SIGNATURE",
                    "Assinatura do aluno inválida ou excede o tamanho máximo de 2 MB.");
            }
        }

        if (!string.IsNullOrWhiteSpace(request.WaiverGuardianSignatureBase64))
        {
            if (!TryDecodeSignature(request.WaiverGuardianSignatureBase64, out guardianSignatureBytes))
            {
                return EnrollmentServiceResult.Fail(
                    StatusCodes.Status400BadRequest,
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

            db.Students.Add(student);

            if (request.LgpdConsentAccepted)
            {
                db.LgpdAuditLogs.Add(new LgpdAuditLog
                {
                    AcademyId = academyId,
                    SubjectStudentId = student.Id,
                    Action = LgpdAuditAction.ConsentGranted,
                    PerformedByRole = isPublicEnrollment ? "Member" : "Admin",
                    ExecutedAtUtc = nowUtc
                });
            }

            await db.SaveChangesAsync(ct);

            return EnrollmentServiceResult.Ok(ToDetailDto(student, today));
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
        List<User> matchedUsers;

        if (normalizedEmail is not null && normalizedCpf is not null)
        {
            matchedUsers = await db.Users
                .IgnoreQueryFilters()
                .Where(u => u.AcademyId == academyId && (u.Email == normalizedEmail || u.Cpf == normalizedCpf))
                .ToListAsync(ct);
        }
        else if (normalizedEmail is not null)
        {
            matchedUsers = await db.Users
                .IgnoreQueryFilters()
                .Where(u => u.AcademyId == academyId && u.Email == normalizedEmail)
                .ToListAsync(ct);
        }
        else if (normalizedCpf is not null)
        {
            matchedUsers = await db.Users
                .IgnoreQueryFilters()
                .Where(u => u.AcademyId == academyId && u.Cpf == normalizedCpf)
                .ToListAsync(ct);
        }
        else
        {
            matchedUsers = [];
        }

        if (matchedUsers.Count > 1)
        {
            return new MemberUserResolution(
                null,
                EnrollmentServiceResult.Fail(
                    StatusCodes.Status409Conflict,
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
                        EnrollmentServiceResult.Fail(
                            StatusCodes.Status409Conflict,
                            "ACCOUNT_CONFLICT",
                            "Esta conta não pode ser vinculada através da matrícula pública."));
                }

                if (string.IsNullOrWhiteSpace(password)
                    || !BCrypt.Net.BCrypt.Verify(password, existing.PasswordHash))
                {
                    return new MemberUserResolution(
                        null,
                        EnrollmentServiceResult.Fail(
                            StatusCodes.Status401Unauthorized,
                            "INVALID_CREDENTIALS",
                            "Credenciais inválidas para vincular à conta existente."));
                }

                if (existing.Cpf is not null
                    && normalizedCpf is not null
                    && !string.Equals(existing.Cpf, normalizedCpf, StringComparison.Ordinal))
                {
                    return new MemberUserResolution(
                        null,
                        EnrollmentServiceResult.Fail(
                            StatusCodes.Status409Conflict,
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
                        EnrollmentServiceResult.Fail(
                            StatusCodes.Status409Conflict,
                            "ACCOUNT_CONFLICT",
                            "O CPF informado diverge do CPF cadastrado para este usuário."));
                }

                var alreadyOwnsAdultProfile = await db.Students
                    .IgnoreQueryFilters()
                    .AnyAsync(
                        s => s.AcademyId == academyId
                            && s.UserId == existing.Id
                            && s.Status != StudentStatus.Anonymized,
                        ct);

                if (alreadyOwnsAdultProfile)
                {
                    return new MemberUserResolution(
                        null,
                        EnrollmentServiceResult.Fail(
                            StatusCodes.Status409Conflict,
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

        db.Users.Add(newUser);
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
            .Select(ComorbidityEndpoints.ToDto)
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
            activeComorbidities);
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
