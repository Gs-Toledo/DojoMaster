namespace DojoMaster.Infrastructure.Gateways;

public sealed class AsaasOptions
{
    public const string SectionName = "Asaas";

    public string ApiKey { get; set; } = string.Empty;
    public string BaseUrl { get; set; } = "https://sandbox.asaas.com/api/v3";
    public string WebhookAccessToken { get; set; } = string.Empty;
}
