using System.Text.Json.Serialization;

namespace DojoMaster.Domain.Enums;

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum InvoiceStatus
{
    Pending,
    Paid,
    Overdue,
    Canceled,
    Waived
}
