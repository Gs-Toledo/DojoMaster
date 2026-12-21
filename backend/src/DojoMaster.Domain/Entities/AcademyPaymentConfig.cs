using DojoMaster.Domain.Enums;

namespace DojoMaster.Domain.Entities;

public sealed class AcademyPaymentConfig
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid AcademyId { get; set; }
    public string Provider { get; set; } = "Asaas";
    public PaymentGatewayEnvironment Environment { get; set; } = PaymentGatewayEnvironment.Sandbox;
    public string EncryptedApiKey { get; set; } = string.Empty;
    public string ApiKeyLast4 { get; set; } = string.Empty;
    public string? EncryptedWebhookToken { get; set; }
    public string? WebhookTokenLast4 { get; set; }
    public string? ConnectedAccountName { get; set; }
    public string? ConnectedAccountDocument { get; set; }
    public string? ConnectedWalletId { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTime? LastTestedAtUtc { get; set; }
    public DateTime UpdatedAtUtc { get; set; } = DateTime.UtcNow;
    public Guid? UpdatedByUserId { get; set; }

    public Academy? Academy { get; set; }
}
