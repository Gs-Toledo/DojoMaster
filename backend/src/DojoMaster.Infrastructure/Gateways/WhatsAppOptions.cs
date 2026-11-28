namespace DojoMaster.Infrastructure.Gateways;

public sealed class WhatsAppOptions
{
    public const string SectionName = "WhatsApp";

    public string AccessToken { get; set; } = string.Empty;
    public string PhoneNumberId { get; set; } = string.Empty;
    public string ApiVersion { get; set; } = "v21.0";
    public string WebhookVerifyToken { get; set; } = "dev-whatsapp-verify-token";
    public string AppSecret { get; set; } = string.Empty;
    public string BaseUrl { get; set; } = "https://graph.facebook.com";
}
