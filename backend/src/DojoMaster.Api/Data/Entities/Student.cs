namespace DojoMaster.Api.Data.Entities;

public enum Sex
{
    M,
    F
}

public enum PlanType
{
    Mensal,
    Trimestral,
    Anual
}

public enum PaymentMethodPreference
{
    BoletoBolix,
    Pix,
    CreditCardRecurring,
    PosCard,
    Cash
}

public enum StudentStatus
{
    Active,
    Paused,
    Inactive,
    Anonymized
}

public enum MedicalCertificateStatus
{
    NotRequired,
    PendingUpload,
    PendingReview,
    Approved,
    Rejected
}

public sealed class Student
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid AcademyId { get; set; }
    public Guid? UserId { get; set; }
    public Guid? GuardianUserId { get; set; }

    public string FullName { get; set; } = string.Empty;
    public string? Cpf { get; set; }
    public DateOnly BirthDate { get; set; }
    public Sex Sex { get; set; }
    public string? AvatarUrl { get; set; }

    public string? AddressJson { get; set; }
    public string? Email { get; set; }
    public string? Phone { get; set; }
    public DateOnly EnrollmentDate { get; set; } = DateOnly.FromDateTime(DateTime.UtcNow);

    public PlanType PlanType { get; set; } = PlanType.Mensal;
    public PaymentMethodPreference PaymentMethod { get; set; } = PaymentMethodPreference.Pix;
    public string? OtherModalityName { get; set; }

    public StudentStatus Status { get; set; } = StudentStatus.Active;
    public DateTime? InactivatedAtUtc { get; set; }
    public DateTime? DeletionRequestedAtUtc { get; set; }
    public DateTime? AnonymizedAtUtc { get; set; }
    public DateTime? DataRetentionUntilUtc { get; set; }

    public DateTime? LgpdConsentAcceptedAtUtc { get; set; }
    public string? LgpdConsentVersion { get; set; }

    public MedicalCertificateStatus MedicalCertificateStatus { get; set; } = MedicalCertificateStatus.NotRequired;
    public string? MedicalCertificateUrl { get; set; }
    public DateOnly? MedicalCertificateValidUntil { get; set; }

    public bool LegacyPaperSigned { get; set; }
    public DateTime? WaiverAcceptedAtUtc { get; set; }
    public string? WaiverIp { get; set; }
    public string? WaiverStudentSignatureUrl { get; set; }
    public string? WaiverGuardianSignatureUrl { get; set; }

    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;

    public Academy? Academy { get; set; }
    public User? User { get; set; }
    public User? GuardianUser { get; set; }
    public ICollection<StudentModality> StudentModalities { get; set; } = new List<StudentModality>();
    public ICollection<StudentTeacher> StudentTeachers { get; set; } = new List<StudentTeacher>();
    public ICollection<ParqForm> ParqForms { get; set; } = new List<ParqForm>();
    public ICollection<ComorbidityFlag> ComorbidityFlags { get; set; } = new List<ComorbidityFlag>();
}

public sealed class StudentModality
{
    public Guid StudentId { get; set; }
    public Guid ModalityId { get; set; }

    public Student? Student { get; set; }
    public Modality? Modality { get; set; }
}

public sealed class StudentTeacher
{
    public Guid StudentId { get; set; }
    public Guid TeacherId { get; set; }

    public Student? Student { get; set; }
    public Teacher? Teacher { get; set; }
}
