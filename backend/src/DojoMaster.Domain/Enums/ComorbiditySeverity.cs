using System.Text.Json.Serialization;

namespace DojoMaster.Domain.Enums;

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum ComorbiditySeverity
{
    Info,
    Attention,
    Critical
}
