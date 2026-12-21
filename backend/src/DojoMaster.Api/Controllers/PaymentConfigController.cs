using DojoMaster.Services.DTOs;
using DojoMaster.Services.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace DojoMaster.Api.Controllers;

[Route("api/academies/me/payment-config")]
[Authorize(Policy = "AdminOnly")]
public sealed class PaymentConfigController(IPaymentConfigService paymentConfigService) : ApiControllerBase
{
    [HttpGet]
    public async Task<IActionResult> Get(CancellationToken cancellationToken)
    {
        var result = await paymentConfigService.GetMyPaymentConfigAsync(cancellationToken);
        return FromResult(result);
    }

    [HttpPost("test")]
    public async Task<IActionResult> TestConnection(
        [FromBody] TestPaymentConfigRequest request,
        CancellationToken cancellationToken)
    {
        var result = await paymentConfigService.TestConnectionAsync(request, cancellationToken);
        return FromResult(result);
    }

    [HttpPut]
    public async Task<IActionResult> Upsert(
        [FromBody] UpsertPaymentConfigRequest request,
        CancellationToken cancellationToken)
    {
        var result = await paymentConfigService.UpsertMyPaymentConfigAsync(request, cancellationToken);
        return FromResult(result);
    }

    [HttpPost("rotate-webhook-token")]
    public async Task<IActionResult> RotateWebhookToken(
        [FromBody] RotateWebhookTokenRequest request,
        CancellationToken cancellationToken)
    {
        var result = await paymentConfigService.RotateWebhookTokenAsync(request, cancellationToken);
        return FromResult(result);
    }
}
