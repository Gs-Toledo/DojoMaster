using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using DojoMaster.Services.Abstractions;
using Microsoft.Extensions.Options;

namespace DojoMaster.Infrastructure.Gateways;

public sealed class MetaWhatsAppClient(
    HttpClient httpClient,
    IOptions<WhatsAppOptions> options) : IWhatsAppClient
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };

    private readonly WhatsAppOptions _options = options.Value;

    public async Task<WhatsAppSendResult> SendBillingTemplateAsync(
        WhatsAppBillingMessage message,
        CancellationToken ct = default)
    {
        var baseUrl = string.IsNullOrWhiteSpace(_options.BaseUrl)
            ? "https://graph.facebook.com"
            : _options.BaseUrl.TrimEnd('/');
        var apiVersion = string.IsNullOrWhiteSpace(_options.ApiVersion)
            ? "v21.0"
            : _options.ApiVersion.Trim('/');
        var phoneNumberId = _options.PhoneNumberId.Trim();

        var url = $"{baseUrl}/{apiVersion}/{phoneNumberId}/messages";
        var normalizedTo = NormalizePhoneDigits(message.RecipientPhone);

        var bodyParameters = new List<object>
        {
            new { type = "text", text = message.StudentName },
            new { type = "text", text = message.AmountFormattedBrl },
            new { type = "text", text = message.DueDateFormattedBr },
            new { type = "text", text = message.BoletoUrl ?? "-" },
            new { type = "text", text = message.PixCopyPaste ?? message.BoletoBarcode ?? "-" }
        };

        var payload = new
        {
            messaging_product = "whatsapp",
            to = normalizedTo,
            type = "template",
            template = new
            {
                name = message.TemplateName,
                language = new { code = "pt_BR" },
                components = new[]
                {
                    new
                    {
                        type = "body",
                        parameters = bodyParameters
                    }
                }
            }
        };

        using var request = new HttpRequestMessage(HttpMethod.Post, url)
        {
            Content = JsonContent.Create(payload, options: JsonOptions)
        };

        if (!string.IsNullOrWhiteSpace(_options.AccessToken))
        {
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _options.AccessToken);
        }

        using var response = await httpClient.SendAsync(request, ct);
        if (!response.IsSuccessStatusCode)
        {
            var errorBody = await response.Content.ReadAsStringAsync(ct);
            return new WhatsAppSendResult(
                Success: false,
                ExternalMessageId: null,
                ErrorMessage: $"Meta Graph API {(int)response.StatusCode}: {errorBody}");
        }

        var responsePayload = await response.Content.ReadFromJsonAsync<MetaSendMessageResponse>(JsonOptions, ct);
        var messageId = responsePayload?.Messages?.FirstOrDefault()?.Id;

        return new WhatsAppSendResult(
            Success: true,
            ExternalMessageId: messageId,
            ErrorMessage: null);
    }

    private static string NormalizePhoneDigits(string phone) =>
        new(phone.Where(char.IsDigit).ToArray());

    private sealed record MetaSendMessageResponse(IReadOnlyList<MetaMessageRef>? Messages);

    private sealed record MetaMessageRef(string? Id);
}
