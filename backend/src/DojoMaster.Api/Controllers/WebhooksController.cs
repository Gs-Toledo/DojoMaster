using System.Security.Cryptography;
using System.Text;
using DojoMaster.Services.Common;
using DojoMaster.Services.DTOs;
using DojoMaster.Services.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace DojoMaster.Api.Controllers;

public sealed class WebhooksController(
    IPaymentWebhookService paymentWebhookService,
    IBillingNotificationService billingNotificationService,
    IConfiguration configuration) : ApiControllerBase
{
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
    public async Task<IActionResult> WhatsAppStatus(
        [FromBody] MetaWhatsAppWebhookPayload payload,
        CancellationToken cancellationToken)
    {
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
