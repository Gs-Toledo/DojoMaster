using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using DojoMaster.Infrastructure.Gateways;
using DojoMaster.Services.Common;
using DojoMaster.Services.DTOs;
using DojoMaster.Services.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;

namespace DojoMaster.Api.Controllers;

public sealed class WebhooksController(
    IPaymentWebhookService paymentWebhookService,
    IPaymentConfigService paymentConfigService,
    IBillingNotificationService billingNotificationService,
    IConfiguration configuration,
    IOptions<WhatsAppOptions> whatsAppOptions) : ApiControllerBase
{
    private static readonly JsonSerializerOptions WebhookJsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };
    [HttpPost("/api/webhooks/asaas")]
    [AllowAnonymous]
    public async Task<IActionResult> Asaas(
        [FromBody] AsaasWebhookPayload payload,
        CancellationToken cancellationToken)
    {
        var expectedToken = configuration["Asaas:WebhookAccessToken"];
        var providedToken = Request.Headers["asaas-access-token"].FirstOrDefault();

        if (!IsValidToken(providedToken, expectedToken))
        {
            return Unauthorized(new ApiError(
                "INVALID_WEBHOOK_TOKEN",
                "Token de autenticação do webhook inválido."));
        }

        var result = await paymentWebhookService.ProcessAsaasEventAsync(payload, cancellationToken);
        return FromResult(result);
    }

    [HttpPost("/api/webhooks/asaas/{academySlug}")]
    [AllowAnonymous]
    public async Task<IActionResult> AsaasByAcademy(
        string academySlug,
        [FromBody] AsaasWebhookPayload payload,
        CancellationToken cancellationToken)
    {
        var providedToken = Request.Headers["asaas-access-token"].FirstOrDefault();
        var isValid = await paymentConfigService.ValidateWebhookTokenForAcademyAsync(
            academySlug,
            providedToken,
            cancellationToken);

        if (!isValid)
        {
            return Unauthorized(new ApiError(
                "INVALID_WEBHOOK_TOKEN",
                "Token de autenticação do webhook inválido."));
        }

        var result = await paymentWebhookService.ProcessAsaasEventAsync(payload, cancellationToken);
        return FromResult(result);
    }

    [HttpGet("/api/webhooks/whatsapp")]
    [AllowAnonymous]
    public IActionResult VerifyWhatsApp(
        [FromQuery(Name = "hub.mode")] string? mode,
        [FromQuery(Name = "hub.verify_token")] string? verifyToken,
        [FromQuery(Name = "hub.challenge")] string? challenge)
    {
        var expectedToken = configuration["WhatsApp:WebhookVerifyToken"];

        if (!string.Equals(mode, "subscribe", StringComparison.Ordinal)
            || !IsValidToken(verifyToken, expectedToken)
            || string.IsNullOrWhiteSpace(challenge))
        {
            return Unauthorized(new ApiError(
                "INVALID_WEBHOOK_TOKEN",
                "Token de verificação do webhook WhatsApp inválido."));
        }

        return Content(challenge, "text/plain", Encoding.UTF8);
    }

    [HttpPost("/api/webhooks/whatsapp")]
    [AllowAnonymous]
    public async Task<IActionResult> WhatsAppStatus(CancellationToken cancellationToken)
    {
        using var buffer = new MemoryStream();
        await Request.Body.CopyToAsync(buffer, cancellationToken);
        var rawBody = buffer.ToArray();

        var appSecret = whatsAppOptions.Value.AppSecret;
        if (!string.IsNullOrWhiteSpace(appSecret))
        {
            var providedSignature = Request.Headers["X-Hub-Signature-256"].FirstOrDefault();
            var computedHash = HMACSHA256.HashData(Encoding.UTF8.GetBytes(appSecret), rawBody);
            var expectedSignature = "sha256=" + Convert.ToHexStringLower(computedHash);

            if (!IsValidToken(providedSignature, expectedSignature))
            {
                return Unauthorized(new ApiError(
                    "INVALID_WEBHOOK_SIGNATURE",
                    "Assinatura do webhook WhatsApp inválida."));
            }
        }

        MetaWhatsAppWebhookPayload? payload;
        try
        {
            payload = rawBody.Length == 0
                ? null
                : JsonSerializer.Deserialize<MetaWhatsAppWebhookPayload>(rawBody, WebhookJsonOptions);
        }
        catch (JsonException)
        {
            return BadRequest(new ApiError(
                "INVALID_WEBHOOK_PAYLOAD",
                "Payload do webhook WhatsApp inválido."));
        }

        if (payload is null)
        {
            return BadRequest(new ApiError(
                "INVALID_WEBHOOK_PAYLOAD",
                "Payload do webhook WhatsApp inválido."));
        }

        var result = await billingNotificationService.ProcessMetaStatusWebhookAsync(payload, cancellationToken);
        return FromResult(result);
    }

    private static bool IsValidToken(string? providedToken, string? expectedToken)
    {
        if (string.IsNullOrWhiteSpace(providedToken) || string.IsNullOrWhiteSpace(expectedToken))
        {
            return false;
        }

        var providedBytes = Encoding.UTF8.GetBytes(providedToken);
        var expectedBytes = Encoding.UTF8.GetBytes(expectedToken);

        return providedBytes.Length == expectedBytes.Length
            && CryptographicOperations.FixedTimeEquals(providedBytes, expectedBytes);
    }
}
