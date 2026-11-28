using DojoMaster.Domain.Enums;

namespace DojoMaster.Services.DTOs;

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
