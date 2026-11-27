using DojoMaster.Api.Data.Entities;

namespace DojoMaster.Api.Features.Pdf;

public sealed record AcademyPdfBranding(
    string AcademyName,
    string? AddressDisplay,
    string PrimaryColor,
    string SecondaryColor);

public sealed record StudentPdfInfo(
    string FullName,
    string? Cpf,
    DateOnly BirthDate,
    Sex Sex,
    string? AddressDisplay,
    string? Email,
    string? Phone,
    DateOnly EnrollmentDate,
    IReadOnlyCollection<string> SelectedModalities,
    string? OtherModalityName,
    PlanType PlanType,
    PaymentMethodPreference PaymentMethod,
    bool IsMinor);

public sealed record GuardianPdfInfo(
    string FullName,
    string? Rg,
    string? Cpf);

public sealed record ParqPdfInfo(
    bool Q1HeartBp,
    bool Q2ChestPain,
    bool Q3Dizziness,
    bool Q4BoneJoint,
    bool Q5ContinuousMedication,
    bool Q6HeartBpTreatment,
    bool Q7SurgeryOrTreatment,
    bool Q8OtherReason,
    string? Location,
    DateTime SignedAtUtc);

public sealed record EnrollmentPdfModel(
    AcademyPdfBranding Academy,
    StudentPdfInfo Student,
    GuardianPdfInfo? Guardian,
    ParqPdfInfo? Parq,
    byte[]? StudentSignatureBytes = null,
    byte[]? GuardianSignatureBytes = null);

public interface IEnrollmentPdfGenerator
{
    byte[] Generate(EnrollmentPdfModel model);
}
