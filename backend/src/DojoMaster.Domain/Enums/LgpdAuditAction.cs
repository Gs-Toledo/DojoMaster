using System.Text.Json.Serialization;

namespace DojoMaster.Domain.Enums;

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum LgpdAuditAction
{
    ConsentGranted,
    ExportRequested,
    DeletionRequested,
    HealthDataPurged,
    PiiAnonymized,
    RetentionAutoPurge
}
