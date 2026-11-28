using System.Text.Json.Serialization;

namespace DojoMaster.Domain.Enums;

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum PaymentMethodPreference
{
    BoletoBolix,
    Pix,
    CreditCardRecurring,
    PosCard,
    Cash
}
