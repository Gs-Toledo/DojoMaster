using System.Text.Json.Serialization;

namespace DojoMaster.Domain.Enums;

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum StudentStatus
{
    Active,
    Paused,
    Inactive,
    Anonymized
}
