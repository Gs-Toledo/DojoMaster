using DojoMaster.Services.DTOs;
using DojoMaster.Services.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace DojoMaster.Api.Controllers;

[Authorize(Policy = "AdminOnly")]
public sealed class NotificationsController(
    IBillingNotificationService billingNotificationService) : ApiControllerBase
{
    [HttpGet("/api/billing/notification-rules")]
    public async Task<IActionResult> GetRules(CancellationToken cancellationToken)
    {
        var result = await billingNotificationService.GetRulesAsync(cancellationToken);
        return FromResult(result);
    }

    [HttpPut("/api/billing/notification-rules")]
    public async Task<IActionResult> UpsertRules(
        [FromBody] UpsertNotificationRulesRequest request,
        CancellationToken cancellationToken)
    {
        var result = await billingNotificationService.UpsertRulesAsync(request, cancellationToken);
        return FromResult(result);
    }

    [HttpGet("/api/billing/notifications")]
    public async Task<IActionResult> ListLogs(
        [FromQuery] Guid? invoiceId,
        [FromQuery] string? status,
        CancellationToken cancellationToken)
    {
        var result = await billingNotificationService.ListLogsAsync(invoiceId, status, cancellationToken);
        return FromResult(result);
    }

    [HttpPost("/api/invoices/{id:guid}/resend-whatsapp")]
    public async Task<IActionResult> ResendWhatsApp(
        Guid id,
        CancellationToken cancellationToken)
    {
        var result = await billingNotificationService.ResendForInvoiceAsync(id, cancellationToken);
        return FromResult(result);
    }
}
