using DojoMaster.Domain.Enums;

namespace DojoMaster.Services.DTOs;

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
    IReadOnlyList<ComorbidityFlagDto>? ComorbidityFlags = null,
    StudentFinancialSummaryDto? FinancialSummary = null,
    IReadOnlyList<InvoiceDto>? Invoices = null,
    bool IsUpToDate = true,
    int OpenInvoicesCount = 0,
    int OverdueInvoicesCount = 0,
    IReadOnlyList<InvoiceDto>? OpenInvoices = null);

public sealed record UpdateStudentTeachersRequest(IReadOnlyList<Guid> TeacherIds);

public sealed record UpdateStudentStatusRequest(string Status);

public sealed record UploadMedicalCertificateRequest(string FileBase64, string ContentType);

public sealed record MedicalCertificateReviewRequest(string Decision, DateOnly? ValidUntil);
