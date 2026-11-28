using System.Text.Json.Serialization;

namespace DojoMaster.Domain.Enums;

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum NotificationTriggerType
{
    BeforeDue = 0,
    OnDueDate = 1,
    AfterDue = 2,
    ManualResend = 3
}
