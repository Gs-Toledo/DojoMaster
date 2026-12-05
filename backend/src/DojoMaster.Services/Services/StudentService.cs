using System.Security.Cryptography;
using DojoMaster.Domain.Entities;
using DojoMaster.Domain.Enums;
using DojoMaster.Services.Abstractions;
using DojoMaster.Services.Abstractions.Repositories;
using DojoMaster.Services.Common;
using DojoMaster.Services.DTOs;

namespace DojoMaster.Services.Services;

public interface IStudentService
{
    Task<ServiceResult<IReadOnlyList<StudentDetailDto>>> ListStudentsAsync(
        CancellationToken ct = default);

    Task<ServiceResult<PagedResult<StudentDetailDto>>> ListStudentsPagedAsync(
        string? search,
        string? status,
        bool? isExempt,
        int? page,
        int? pageSize,
        CancellationToken ct = default);

    Task<ServiceResult<StudentDetailDto>> GetStudentByIdAsync(
        Guid id,
        CancellationToken ct = default);

    Task<ServiceResult<StudentDetailDto>> UpdateStudentAsync(
        Guid id,
        UpdateStudentRequest request,
        CancellationToken ct = default);

    Task<ServiceResult<QuickCreateStudentResponse>> QuickCreateStudentAsync(
        QuickCreateStudentRequest request,
        CancellationToken ct = default);

    Task<ServiceResult<StudentDetailDto>> UpdateStudentTeachersAsync(
        Guid id,
        UpdateStudentTeachersRequest request,
        CancellationToken ct = default);

    Task<ServiceResult<StudentDetailDto>> UpdateStudentStatusAsync(
        Guid id,
        UpdateStudentStatusRequest request,
        CancellationToken ct = default);

    Task<ServiceResult<StudentDetailDto>> UploadMedicalCertificateAsync(
        Guid id,
        UploadMedicalCertificateRequest request,
        CancellationToken ct = default);

    Task<ServiceResult<StudentDetailDto>> ReviewMedicalCertificateAsync(
        Guid id,
        MedicalCertificateReviewRequest request,
        CancellationToken ct = default);

    Task<ServiceResult<IReadOnlyList<StudentDetailDto>>> GetMyProfilesAsync(
        CancellationToken ct = default);

    Task<ServiceResult<IReadOnlyList<StudentDetailDto>>> GetTeacherStudentsAsync(
        bool? hasComorbidity,
        bool? medicalCertPending,
        string? status,
        string? financialStatus = null,
        CancellationToken ct = default);
}

public sealed class StudentService(
    ITenantContext tenantContext,
    IAcademyRepository academyRepository,
    IUserRepository userRepository,
    IModalityRepository modalityRepository,
    ITeacherRepository teacherRepository,
    IStudentRepository studentRepository,
    ISubscriptionRepository subscriptionRepository,
    ISubscriptionService subscriptionService,
    IInvoiceRepository invoiceRepository,
    IPaymentGateway paymentGateway,
    IUnitOfWork unitOfWork,
    IFileStorage fileStorage) : IStudentService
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

    public async Task<ServiceResult<IReadOnlyList<StudentDetailDto>>> ListStudentsAsync(
        CancellationToken ct = default)
    {
        var paged = await ListStudentsPagedAsync(null, null, null, null, null, ct);
        if (!paged.IsSuccess)
        {
            return ServiceResult<IReadOnlyList<StudentDetailDto>>.Fail(paged.StatusCode, paged.Error);
        }

        return ServiceResult<IReadOnlyList<StudentDetailDto>>.Ok(paged.Value!.Items);
    }

    public async Task<ServiceResult<PagedResult<StudentDetailDto>>> ListStudentsPagedAsync(
        string? search,
        string? status,
        bool? isExempt,
        int? page,
        int? pageSize,
        CancellationToken ct = default)
    {
        if (tenantContext.AcademyId is null)
        {
            return ServiceResult<PagedResult<StudentDetailDto>>.Forbidden();
        }

        StudentStatus? parsedStatus = null;
        if (!string.IsNullOrWhiteSpace(status))
        {
            var trimmed = status.Trim();
            if (int.TryParse(trimmed, out _)
                || !Enum.TryParse<StudentStatus>(trimmed, ignoreCase: true, out var statusVal)
                || !Enum.IsDefined(statusVal))
            {
                return ServiceResult<PagedResult<StudentDetailDto>>.BadRequest(
                    "INVALID_STATUS",
                    "Status informado é inválido.");
            }

            parsedStatus = statusVal;
        }

        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var students = await studentRepository.ListWithDetailsOrderedNoTrackingAsync(ct);

        IEnumerable<Student> filtered = students;
        if (parsedStatus.HasValue)
        {
            filtered = filtered.Where(s => s.Status == parsedStatus.Value);
        }

        if (isExempt.HasValue)
        {
            filtered = filtered.Where(s => s.IsExempt == isExempt.Value);
        }

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim().ToLowerInvariant();
            var digits = new string(term.Where(char.IsDigit).ToArray());
            filtered = filtered.Where(s =>
                s.FullName.ToLowerInvariant().Contains(term)
                || (s.Email is not null && s.Email.ToLowerInvariant().Contains(term))
                || (!string.IsNullOrEmpty(digits) && s.Cpf is not null && s.Cpf.Contains(digits)));
        }

        var materialized = filtered.ToList();
        var totalCount = materialized.Count;
        var resolvedPage = Math.Max(1, page ?? 1);
        var resolvedPageSize = pageSize.HasValue ? Math.Clamp(pageSize.Value, 1, 200) : Math.Max(1, totalCount);

        var items = (page.HasValue || pageSize.HasValue
                ? materialized.Skip((resolvedPage - 1) * resolvedPageSize).Take(resolvedPageSize)
                : materialized)
            .Select(s => EnrollmentService.ToDetailDto(s, today, fileStorage))
            .ToList();

        return ServiceResult<PagedResult<StudentDetailDto>>.Ok(
            new PagedResult<StudentDetailDto>(items, totalCount, resolvedPage, resolvedPageSize));
    }

    public async Task<ServiceResult<StudentDetailDto>> UpdateStudentAsync(
        Guid id,
        UpdateStudentRequest request,
        CancellationToken ct = default)
    {
        if (tenantContext.AcademyId is not Guid academyId)
        {
            return ServiceResult<StudentDetailDto>.Forbidden();
        }

        if (request is null)
        {
            return ServiceResult<StudentDetailDto>.BadRequest("INVALID_REQUEST", "Dados de atualização inválidos.");
        }

        var student = await studentRepository.GetByIdWithDetailsAsync(id, ct);
        if (student is null)
        {
            return ServiceResult<StudentDetailDto>.NotFound("STUDENT_NOT_FOUND", "Aluno não encontrado.");
        }

        if (student.Status == StudentStatus.Anonymized)
        {
            return ServiceResult<StudentDetailDto>.Conflict("ALREADY_ANONYMIZED", "Titular já anonimizado.");
        }

        if (request.FullName is not null)
        {
            var trimmed = PasswordPolicy.Sanitize(request.FullName);
            if (string.IsNullOrWhiteSpace(trimmed))
            {
                return ServiceResult<StudentDetailDto>.BadRequest("INVALID_REQUEST", "Nome completo não pode ficar vazio.");
            }

            student.FullName = trimmed;
        }

        if (request.BirthDate.HasValue)
        {
            student.BirthDate = request.BirthDate.Value;
        }

        if (request.Sex.HasValue)
        {
            if (!Enum.IsDefined(request.Sex.Value))
            {
                return ServiceResult<StudentDetailDto>.BadRequest("INVALID_REQUEST", "Sexo inválido.");
            }

            student.Sex = request.Sex.Value;
        }

        if (request.PlanType.HasValue)
        {
            if (!Enum.IsDefined(request.PlanType.Value))
            {
                return ServiceResult<StudentDetailDto>.BadRequest("INVALID_REQUEST", "Tipo de plano inválido.");
            }

            student.PlanType = request.PlanType.Value;
        }

        if (request.PaymentMethod.HasValue)
        {
            if (!Enum.IsDefined(request.PaymentMethod.Value))
            {
                return ServiceResult<StudentDetailDto>.BadRequest("INVALID_REQUEST", "Forma de pagamento inválida.");
            }

            student.PaymentMethod = request.PaymentMethod.Value;
        }

        if (request.Phone is not null)
        {
            var cleanedPhone = PasswordPolicy.Sanitize(request.Phone);
            student.Phone = string.IsNullOrWhiteSpace(cleanedPhone) ? null : cleanedPhone;
        }

        if (request.Email is not null)
        {
            var normalizedEmail = EnrollmentService.NormalizeEmail(PasswordPolicy.Sanitize(request.Email));
            if (normalizedEmail is not null && !normalizedEmail.Contains('@'))
            {
                return ServiceResult<StudentDetailDto>.BadRequest("INVALID_REQUEST", "E-mail inválido.");
            }

            if (student.UserId.HasValue
                && normalizedEmail is not null
                && !string.Equals(student.Email, normalizedEmail, StringComparison.OrdinalIgnoreCase))
            {
                var emailTaken = await userRepository.ExistsByEmailAsync(academyId, normalizedEmail, ct);
                if (emailTaken)
                {
                    return ServiceResult<StudentDetailDto>.Conflict(
                        "EMAIL_ALREADY_EXISTS",
                        "Este e-mail já está em uso nesta academia.");
                }
            }

            student.Email = normalizedEmail;
        }

        if (student.UserId.HasValue)
        {
            var linkedUser = await userRepository.GetByIdAndAcademyAsync(student.UserId.Value, academyId, ct);
            if (linkedUser is not null)
            {
                linkedUser.FullName = student.FullName;
                if (!string.IsNullOrWhiteSpace(student.Email))
                {
                    linkedUser.Email = student.Email;
                }

                linkedUser.PhoneWhatsapp = student.Phone;
            }
        }

        if (request.ModalityIds is not null)
        {
            var distinctIds = request.ModalityIds.Distinct().ToList();
            if (distinctIds.Count > 0)
            {
                var validCount = await modalityRepository.CountByAcademyAndIdsIgnoreFiltersAsync(academyId, distinctIds, ct);
                if (validCount != distinctIds.Count)
                {
                    return ServiceResult<StudentDetailDto>.BadRequest(
                        "INVALID_MODALITY",
                        "Uma ou mais modalidades selecionadas são inválidas.");
                }
            }

            student.StudentModalities.Clear();
            foreach (var modalityId in distinctIds)
            {
                student.StudentModalities.Add(new StudentModality
                {
                    StudentId = student.Id,
                    ModalityId = modalityId
                });
            }
        }

        if (request.IsExempt.HasValue)
        {
            var wasExempt = student.IsExempt;
            student.IsExempt = request.IsExempt.Value;

            if (!wasExempt && student.IsExempt)
            {
                var activeSubs = await subscriptionRepository.ListActiveOrPausedByStudentIdAsync(student.Id, ct);
                foreach (var sub in activeSubs)
                {
                    if (!string.IsNullOrWhiteSpace(sub.ExternalSubscriptionId))
                    {
                        try
                        {
                            await paymentGateway.CancelSubscriptionAsync(sub.ExternalSubscriptionId, ct);
                        }
                        catch (Exception) when (!ct.IsCancellationRequested)
                        {
                        }
                    }

                    sub.Status = SubscriptionStatus.Canceled;
                    sub.CanceledAtUtc = DateTime.UtcNow;
                }

                var openInvoices = await invoiceRepository.ListOpenByStudentIdAsync(student.Id, ct);
                foreach (var invoice in openInvoices)
                {
                    if (!string.IsNullOrWhiteSpace(invoice.ExternalChargeId))
                    {
                        try
                        {
                            await paymentGateway.CancelChargeAsync(invoice.ExternalChargeId, ct);
                        }
                        catch (Exception) when (!ct.IsCancellationRequested)
                        {
                        }
                    }

                    invoice.Status = InvoiceStatus.Canceled;
                    invoice.CanceledReason = "Aluno marcado como bolsista/isento";
                }
            }
        }

        await unitOfWork.SaveChangesAsync(ct);

        var reloaded = await studentRepository.GetByIdWithDetailsNoTrackingAsync(student.Id, ct);
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        return ServiceResult<StudentDetailDto>.Ok(
            EnrollmentService.ToDetailDto(reloaded ?? student, today, fileStorage));
    }

    public async Task<ServiceResult<QuickCreateStudentResponse>> QuickCreateStudentAsync(
        QuickCreateStudentRequest request,
        CancellationToken ct = default)
    {
        if (tenantContext.AcademyId is not Guid academyId)
        {
            return ServiceResult<QuickCreateStudentResponse>.Forbidden();
        }

        var fullName = PasswordPolicy.Sanitize(request.FullName);
        if (string.IsNullOrWhiteSpace(fullName) || !Enum.IsDefined(request.Sex))
        {
            return ServiceResult<QuickCreateStudentResponse>.BadRequest(
                "INVALID_REQUEST",
                "Informe nome completo e sexo válidos.");
        }

        var normalizedEmail = EnrollmentService.NormalizeEmail(PasswordPolicy.Sanitize(request.Email));
        if (normalizedEmail is not null && !normalizedEmail.Contains('@'))
        {
            return ServiceResult<QuickCreateStudentResponse>.BadRequest("INVALID_REQUEST", "E-mail inválido.");
        }

        var normalizedCpf = EnrollmentService.NormalizeCpf(request.Cpf);
        if (normalizedCpf is not null && normalizedCpf.Length != 11)
        {
            return ServiceResult<QuickCreateStudentResponse>.BadRequest("INVALID_REQUEST", "CPF deve conter 11 dígitos.");
        }

        if (normalizedCpf is not null
            && await studentRepository.ExistsByAcademyAndCpfIgnoreFiltersAsync(academyId, normalizedCpf, ct))
        {
            return ServiceResult<QuickCreateStudentResponse>.Conflict(
                "DUPLICATE_CPF",
                "Este CPF já está cadastrado nesta academia.");
        }

        var distinctModalityIds = request.ModalityIds?.Distinct().ToList() ?? [];
        if (distinctModalityIds.Count > 0)
        {
            var validCount = await modalityRepository.CountByAcademyAndIdsIgnoreFiltersAsync(academyId, distinctModalityIds, ct);
            if (validCount != distinctModalityIds.Count)
            {
                return ServiceResult<QuickCreateStudentResponse>.BadRequest(
                    "INVALID_MODALITY",
                    "Uma ou mais modalidades selecionadas são inválidas.");
            }
        }

        User? createdUser = null;
        string? tempPassword = null;
        if (normalizedEmail is not null)
        {
            if (await userRepository.ExistsByEmailAsync(academyId, normalizedEmail, ct))
            {
                return ServiceResult<QuickCreateStudentResponse>.Conflict(
                    "EMAIL_ALREADY_EXISTS",
                    "Este e-mail já está em uso nesta academia.");
            }

            tempPassword = GenerateTemporaryPassword();
            createdUser = new User
            {
                Id = Guid.NewGuid(),
                AcademyId = academyId,
                FullName = fullName,
                Email = normalizedEmail,
                Cpf = normalizedCpf,
                PhoneWhatsapp = string.IsNullOrWhiteSpace(request.Phone) ? null : PasswordPolicy.Sanitize(request.Phone),
                PasswordHash = BCrypt.Net.BCrypt.HashPassword(tempPassword),
                Role = UserRole.Member,
                IsActive = true,
                MustChangePassword = true,
                CreatedAtUtc = DateTime.UtcNow
            };
            userRepository.Add(createdUser);
        }

        var student = new Student
        {
            Id = Guid.NewGuid(),
            AcademyId = academyId,
            UserId = createdUser?.Id,
            FullName = fullName,
            Cpf = normalizedCpf,
            BirthDate = request.BirthDate,
            Sex = request.Sex,
            Email = normalizedEmail,
            Phone = string.IsNullOrWhiteSpace(request.Phone) ? null : PasswordPolicy.Sanitize(request.Phone),
            EnrollmentDate = DateOnly.FromDateTime(DateTime.UtcNow),
            PaymentMethod = request.PaymentMethod ?? PaymentMethodPreference.Pix,
            Status = StudentStatus.Active,
            IsExempt = request.IsExempt,
            LegacyPaperSigned = true,
            CreatedAtUtc = DateTime.UtcNow
        };

        foreach (var modalityId in distinctModalityIds)
        {
            student.StudentModalities.Add(new StudentModality
            {
                StudentId = student.Id,
                ModalityId = modalityId
            });
        }

        studentRepository.Add(student);
        await unitOfWork.SaveChangesAsync(ct);

        if (!student.IsExempt && request.PlanId.HasValue)
        {
            var subResult = await subscriptionService.CreateAsync(
                new CreateSubscriptionRequest(
                    StudentId: student.Id,
                    PlanId: request.PlanId.Value,
                    PaymentMethod: request.PaymentMethod ?? PaymentMethodPreference.Pix,
                    DiscountCents: Math.Max(0, request.DiscountCents),
                    DueDay: request.DueDay is >= 1 and <= 28 ? request.DueDay.Value : 10,
                    FirstDueDate: null,
                    CreditCardToken: null),
                ct);

            if (!subResult.IsSuccess)
            {
                return ServiceResult<QuickCreateStudentResponse>.Fail(subResult.StatusCode, subResult.Error);
            }
        }

        var reloaded = await studentRepository.GetByIdWithDetailsNoTrackingAsync(student.Id, ct);
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var dto = EnrollmentService.ToDetailDto(reloaded ?? student, today, fileStorage);

        return ServiceResult<QuickCreateStudentResponse>.Created(
            new QuickCreateStudentResponse(dto, tempPassword),
            $"/api/students/{student.Id}");
    }

    private static string GenerateTemporaryPassword()
    {
        const string letters = "ABCDEFGHJKLMNPQRSTUVWXYZabcdefghijkmnpqrstuvwxyz";
        const string digits = "23456789";
        Span<char> chars = stackalloc char[10];
        for (var i = 0; i < 6; i++)
        {
            chars[i] = letters[RandomNumberGenerator.GetInt32(letters.Length)];
        }

        for (var i = 6; i < 10; i++)
        {
            chars[i] = digits[RandomNumberGenerator.GetInt32(digits.Length)];
        }

        return new string(chars);
    }

    public async Task<ServiceResult<StudentDetailDto>> GetStudentByIdAsync(
        Guid id,
        CancellationToken ct = default)
    {
        if (tenantContext.AcademyId is null || tenantContext.UserId is not Guid userId)
        {
            return ServiceResult<StudentDetailDto>.Forbidden();
        }

        var student = await studentRepository.GetByIdWithDetailsNoTrackingAsync(id, ct);
        if (student is null)
        {
            return ServiceResult<StudentDetailDto>.NotFound("STUDENT_NOT_FOUND", "Aluno não encontrado.");
        }

        var role = tenantContext.Role;
        var isTeacher = string.Equals(role, UserRole.Teacher.ToString(), StringComparison.OrdinalIgnoreCase);
        if (string.Equals(role, UserRole.Admin.ToString(), StringComparison.OrdinalIgnoreCase))
        {
            // Admin has access to all students in the current academy
        }
        else if (isTeacher)
        {
            var teacherId = await teacherRepository.GetTeacherIdByUserIdNoTrackingAsync(userId, ct);
            var isAssigned = teacherId is not null
                && student.StudentTeachers.Any(st => st.TeacherId == teacherId.Value);

            if (!isAssigned)
            {
                return ServiceResult<StudentDetailDto>.Forbidden("Você não tem permissão para acessar este aluno.");
            }
        }
        else
        {
            var isOwnerOrGuardian = student.UserId == userId || student.GuardianUserId == userId;
            if (!isOwnerOrGuardian)
            {
                return ServiceResult<StudentDetailDto>.Forbidden("Você não tem permissão para acessar este aluno.");
            }
        }

        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var invoices = await invoiceRepository.ListByStudentIdsNoTrackingAsync([student.Id], ct);
        var dto = EnrichWithFinancialData(
            EnrollmentService.ToDetailDto(student, today, fileStorage),
            invoices,
            includeFullHistory: !isTeacher);

        return ServiceResult<StudentDetailDto>.Ok(dto);
    }

    public async Task<ServiceResult<StudentDetailDto>> UpdateStudentTeachersAsync(
        Guid id,
        UpdateStudentTeachersRequest request,
        CancellationToken ct = default)
    {
        if (tenantContext.AcademyId is null)
        {
            return ServiceResult<StudentDetailDto>.Forbidden();
        }

        var student = await studentRepository.GetByIdWithDetailsAsync(id, ct);
        if (student is null)
        {
            return ServiceResult<StudentDetailDto>.NotFound("STUDENT_NOT_FOUND", "Aluno não encontrado.");
        }

        if (student.Status == StudentStatus.Anonymized)
        {
            return ServiceResult<StudentDetailDto>.Conflict("ALREADY_ANONYMIZED", "Titular já anonimizado.");
        }

        var distinctTeacherIds = (request.TeacherIds ?? [])
            .Distinct()
            .ToList();

        var validTeachers = distinctTeacherIds.Count == 0
            ? new List<Teacher>()
            : await teacherRepository.GetByIdsAsync(distinctTeacherIds, ct);

        if (validTeachers.Count != distinctTeacherIds.Count)
        {
            return ServiceResult<StudentDetailDto>.BadRequest(
                "INVALID_TEACHER",
                "Um ou mais professores informados são inválidos.");
        }

        var desiredTeacherIds = distinctTeacherIds.ToHashSet();
        var toRemove = student.StudentTeachers
            .Where(st => !desiredTeacherIds.Contains(st.TeacherId))
            .ToList();

        foreach (var link in toRemove)
        {
            student.StudentTeachers.Remove(link);
            studentRepository.RemoveStudentTeacher(link);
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

        await unitOfWork.SaveChangesAsync(ct);

        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var invoices = await invoiceRepository.ListByStudentIdsNoTrackingAsync([student.Id], ct);
        var dto = EnrichWithFinancialData(
            EnrollmentService.ToDetailDto(student, today, fileStorage),
            invoices,
            includeFullHistory: true);

        return ServiceResult<StudentDetailDto>.Ok(dto);
    }

    public async Task<ServiceResult<StudentDetailDto>> UpdateStudentStatusAsync(
        Guid id,
        UpdateStudentStatusRequest request,
        CancellationToken ct = default)
    {
        if (tenantContext.AcademyId is null)
        {
            return ServiceResult<StudentDetailDto>.Forbidden();
        }

        var rawStatus = request.Status?.Trim();
        if (string.IsNullOrWhiteSpace(rawStatus)
            || int.TryParse(rawStatus, out _)
            || !Enum.TryParse<StudentStatus>(rawStatus, ignoreCase: true, out var parsedStatus)
            || !Enum.IsDefined(parsedStatus)
            || parsedStatus == StudentStatus.Anonymized)
        {
            return ServiceResult<StudentDetailDto>.BadRequest(
                "INVALID_STATUS",
                "Status inválido. Informe 'Active', 'Paused' ou 'Inactive'.");
        }

        var student = await studentRepository.GetByIdWithDetailsAsync(id, ct);
        if (student is null)
        {
            return ServiceResult<StudentDetailDto>.NotFound("STUDENT_NOT_FOUND", "Aluno não encontrado.");
        }

        if (student.Status == StudentStatus.Anonymized)
        {
            return ServiceResult<StudentDetailDto>.Conflict("ALREADY_ANONYMIZED", "Titular já anonimizado.");
        }

        var wasAlreadyInactive = student.Status == StudentStatus.Inactive;
        student.Status = parsedStatus;

        if (parsedStatus == StudentStatus.Inactive)
        {
            if (!wasAlreadyInactive || student.InactivatedAtUtc is null || student.DataRetentionUntilUtc is null)
            {
                var utcNow = DateTime.UtcNow;
                var retentionDays = await academyRepository.GetDefaultRetentionDaysNoTrackingAsync(
                    student.AcademyId,
                    ct);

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

        if (parsedStatus is StudentStatus.Paused or StudentStatus.Inactive)
        {
            var subscriptionsToUpdate = parsedStatus == StudentStatus.Inactive
                ? await subscriptionRepository.ListActiveOrPausedByStudentIdAsync(student.Id, ct)
                : await subscriptionRepository.ListActiveByStudentIdAsync(student.Id, ct);

            foreach (var subscription in subscriptionsToUpdate)
            {
                if (subscription.Status == SubscriptionStatus.Active
                    && !string.IsNullOrWhiteSpace(subscription.ExternalSubscriptionId))
                {
                    await paymentGateway.CancelSubscriptionAsync(subscription.ExternalSubscriptionId, ct);
                }

                subscription.Status = parsedStatus == StudentStatus.Paused
                    ? SubscriptionStatus.Paused
                    : SubscriptionStatus.Canceled;
            }

            var pendingInvoices = await invoiceRepository.ListPendingByStudentIdAsync(student.Id, ct);
            foreach (var invoice in pendingInvoices)
            {
                if (!string.IsNullOrWhiteSpace(invoice.ExternalChargeId))
                {
                    await paymentGateway.CancelChargeAsync(invoice.ExternalChargeId, ct);
                }

                invoice.Status = InvoiceStatus.Canceled;
                invoice.CanceledReason = "Matrícula trancada/inativa";
            }
        }

        await unitOfWork.SaveChangesAsync(ct);

        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var invoices = await invoiceRepository.ListByStudentIdsNoTrackingAsync([student.Id], ct);
        var dto = EnrichWithFinancialData(
            EnrollmentService.ToDetailDto(student, today, fileStorage),
            invoices,
            includeFullHistory: true);

        return ServiceResult<StudentDetailDto>.Ok(dto);
    }

    public async Task<ServiceResult<StudentDetailDto>> UploadMedicalCertificateAsync(
        Guid id,
        UploadMedicalCertificateRequest request,
        CancellationToken ct = default)
    {
        if (tenantContext.AcademyId is null || tenantContext.UserId is not Guid userId)
        {
            return ServiceResult<StudentDetailDto>.Forbidden();
        }

        var student = await studentRepository.GetByIdWithDetailsAsync(id, ct);
        if (student is null)
        {
            return ServiceResult<StudentDetailDto>.NotFound("STUDENT_NOT_FOUND", "Aluno não encontrado.");
        }

        var isAdmin = string.Equals(tenantContext.Role, UserRole.Admin.ToString(), StringComparison.OrdinalIgnoreCase);
        var isOwnerOrGuardian = student.UserId == userId || student.GuardianUserId == userId;

        if (!isAdmin && !isOwnerOrGuardian)
        {
            return ServiceResult<StudentDetailDto>.Forbidden(
                "Você não tem permissão para enviar atestado médico para este aluno.");
        }

        if (student.Status == StudentStatus.Anonymized)
        {
            return ServiceResult<StudentDetailDto>.Conflict("ALREADY_ANONYMIZED", "Titular já anonimizado.");
        }

        var contentType = request.ContentType?.Trim();
        if (string.IsNullOrWhiteSpace(contentType)
            || !AllowedMedicalCertificateMimeTypes.Contains(contentType)
            || string.IsNullOrWhiteSpace(request.FileBase64)
            || !TryDecodeMedicalCertificate(request.FileBase64, out var fileBytes))
        {
            return ServiceResult<StudentDetailDto>.BadRequest(
                "INVALID_MEDICAL_CERTIFICATE",
                "Atestado médico inválido. Envie PDF, PNG, JPEG ou WEBP com até 5 MB.");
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
                ct);

            student.MedicalCertificateUrl = savedStorageKey;
            student.MedicalCertificateStatus = MedicalCertificateStatus.PendingReview;
            student.MedicalCertificateValidUntil = null;

            await unitOfWork.SaveChangesAsync(ct);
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
        var invoices = await invoiceRepository.ListByStudentIdsNoTrackingAsync([student.Id], ct);
        var dto = EnrichWithFinancialData(
            EnrollmentService.ToDetailDto(student, today, fileStorage),
            invoices,
            includeFullHistory: true);

        return ServiceResult<StudentDetailDto>.Ok(dto);
    }

    public async Task<ServiceResult<StudentDetailDto>> ReviewMedicalCertificateAsync(
        Guid id,
        MedicalCertificateReviewRequest request,
        CancellationToken ct = default)
    {
        if (tenantContext.AcademyId is null)
        {
            return ServiceResult<StudentDetailDto>.Forbidden();
        }

        var decision = request.Decision?.Trim();
        var isApproved = string.Equals(decision, "Approved", StringComparison.OrdinalIgnoreCase);
        var isRejected = string.Equals(decision, "Rejected", StringComparison.OrdinalIgnoreCase);

        if (!isApproved && !isRejected)
        {
            return ServiceResult<StudentDetailDto>.BadRequest(
                "INVALID_REVIEW_STATUS",
                "Status de revisão inválido. Informe 'Approved' ou 'Rejected'.");
        }

        var student = await studentRepository.GetByIdWithDetailsAsync(id, ct);
        if (student is null)
        {
            return ServiceResult<StudentDetailDto>.NotFound("STUDENT_NOT_FOUND", "Aluno não encontrado.");
        }

        if (student.Status == StudentStatus.Anonymized)
        {
            return ServiceResult<StudentDetailDto>.Conflict("ALREADY_ANONYMIZED", "Titular já anonimizado.");
        }

        student.MedicalCertificateStatus = isApproved
            ? MedicalCertificateStatus.Approved
            : MedicalCertificateStatus.Rejected;
        student.MedicalCertificateValidUntil = isApproved ? request.ValidUntil : null;

        await unitOfWork.SaveChangesAsync(ct);

        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var invoices = await invoiceRepository.ListByStudentIdsNoTrackingAsync([student.Id], ct);
        var dto = EnrichWithFinancialData(
            EnrollmentService.ToDetailDto(student, today, fileStorage),
            invoices,
            includeFullHistory: true);

        return ServiceResult<StudentDetailDto>.Ok(dto);
    }

    public async Task<ServiceResult<IReadOnlyList<StudentDetailDto>>> GetMyProfilesAsync(
        CancellationToken ct = default)
    {
        if (tenantContext.AcademyId is null || tenantContext.UserId is not Guid userId)
        {
            return ServiceResult<IReadOnlyList<StudentDetailDto>>.Forbidden();
        }

        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var profiles = await studentRepository.ListByUserOrGuardianWithDetailsNoTrackingAsync(userId, ct);
        var studentIds = profiles.Select(p => p.Id).ToList();
        var allInvoices = await invoiceRepository.ListByStudentIdsNoTrackingAsync(studentIds, ct);
        var invoicesByStudent = allInvoices
            .GroupBy(i => i.StudentId)
            .ToDictionary(g => g.Key, g => (IReadOnlyList<Invoice>)g.ToList());

        var result = profiles
            .Select(s =>
            {
                var studentInvoices = invoicesByStudent.TryGetValue(s.Id, out var list)
                    ? list
                    : Array.Empty<Invoice>();
                return EnrichWithFinancialData(
                    EnrollmentService.ToDetailDto(s, today, fileStorage),
                    studentInvoices,
                    includeFullHistory: true);
            })
            .ToList();

        return ServiceResult<IReadOnlyList<StudentDetailDto>>.Ok(result);
    }

    public async Task<ServiceResult<IReadOnlyList<StudentDetailDto>>> GetTeacherStudentsAsync(
        bool? hasComorbidity,
        bool? medicalCertPending,
        string? status,
        string? financialStatus = null,
        CancellationToken ct = default)
    {
        if (tenantContext.AcademyId is null || tenantContext.UserId is not Guid userId)
        {
            return ServiceResult<IReadOnlyList<StudentDetailDto>>.Forbidden();
        }

        StudentStatus? parsedStatus = null;
        if (!string.IsNullOrWhiteSpace(status))
        {
            var trimmedStatus = status.Trim();
            if (int.TryParse(trimmedStatus, out _)
                || !Enum.TryParse<StudentStatus>(trimmedStatus, ignoreCase: true, out var statusValue)
                || !Enum.IsDefined(statusValue))
            {
                return ServiceResult<IReadOnlyList<StudentDetailDto>>.BadRequest(
                    "INVALID_REQUEST",
                    "Status de aluno inválido.");
            }

            parsedStatus = statusValue;
        }

        bool? filterUpToDate = null;
        if (!string.IsNullOrWhiteSpace(financialStatus))
        {
            var trimmedFinancial = financialStatus.Trim();
            if (string.Equals(trimmedFinancial, "UpToDate", StringComparison.OrdinalIgnoreCase))
            {
                filterUpToDate = true;
            }
            else if (string.Equals(trimmedFinancial, "Overdue", StringComparison.OrdinalIgnoreCase))
            {
                filterUpToDate = false;
            }
            else
            {
                return ServiceResult<IReadOnlyList<StudentDetailDto>>.BadRequest(
                    "INVALID_REQUEST",
                    "Status financeiro inválido. Informe 'UpToDate' ou 'Overdue'.");
            }
        }

        Guid? filterTeacherId = null;
        if (string.Equals(tenantContext.Role, UserRole.Teacher.ToString(), StringComparison.OrdinalIgnoreCase))
        {
            var teacherId = await teacherRepository.GetTeacherIdByUserIdNoTrackingAsync(userId, ct);
            if (teacherId is null)
            {
                return ServiceResult<IReadOnlyList<StudentDetailDto>>.Ok(Array.Empty<StudentDetailDto>());
            }

            filterTeacherId = teacherId.Value;
        }

        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var students = await studentRepository.ListFilteredWithDetailsNoTrackingAsync(
            filterTeacherId,
            hasComorbidity,
            medicalCertPending,
            parsedStatus,
            ct);

        var studentIds = students.Select(s => s.Id).ToList();
        var allInvoices = await invoiceRepository.ListByStudentIdsNoTrackingAsync(studentIds, ct);
        var invoicesByStudent = allInvoices
            .GroupBy(i => i.StudentId)
            .ToDictionary(g => g.Key, g => (IReadOnlyList<Invoice>)g.ToList());

        var result = students
            .Select(s =>
            {
                var studentInvoices = invoicesByStudent.TryGetValue(s.Id, out var list)
                    ? list
                    : Array.Empty<Invoice>();
                return EnrichWithFinancialData(
                    EnrollmentService.ToDetailDto(s, today, fileStorage),
                    studentInvoices,
                    includeFullHistory: false);
            })
            .Where(dto => !filterUpToDate.HasValue || dto.IsUpToDate == filterUpToDate.Value)
            .ToList();

        return ServiceResult<IReadOnlyList<StudentDetailDto>>.Ok(result);
    }

    private static StudentDetailDto EnrichWithFinancialData(
        StudentDetailDto dto,
        IReadOnlyList<Invoice> invoices,
        bool includeFullHistory)
    {
        var openInvoices = invoices
            .Where(i => i.Status is InvoiceStatus.Pending or InvoiceStatus.Overdue)
            .OrderBy(i => i.DueDate)
            .ThenByDescending(i => i.CreatedAtUtc)
            .Select(InvoiceService.ToDto)
            .ToList();

        var overdueCount = invoices.Count(i => i.Status == InvoiceStatus.Overdue);
        var isUpToDate = overdueCount == 0;

        var summary = new StudentFinancialSummaryDto(
            IsUpToDate: isUpToDate,
            OpenInvoicesCount: openInvoices.Count,
            OverdueInvoicesCount: overdueCount,
            OpenInvoices: openInvoices);

        var history = includeFullHistory
            ? invoices
                .OrderByDescending(i => i.DueDate)
                .ThenByDescending(i => i.CreatedAtUtc)
                .Select(InvoiceService.ToDto)
                .ToList()
            : null;

        return dto with
        {
            FinancialSummary = summary,
            Invoices = history,
            IsUpToDate = isUpToDate,
            OpenInvoicesCount = openInvoices.Count,
            OverdueInvoicesCount = overdueCount,
            OpenInvoices = openInvoices
        };
    }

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
