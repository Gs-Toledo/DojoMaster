using System.Text.Json.Serialization;

namespace DojoMaster.Domain.Enums;

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum MedicalCertificateStatus
{
    NotRequired,
    PendingUpload,
    PendingReview,
    Approved,
    Rejected
}
