using DojoMaster.Services.DTOs;
using DojoMaster.Services.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace DojoMaster.Api.Controllers;

[Route("api/invoices")]
[Authorize(Policy = "AdminOnly")]
public sealed class InvoicesController(IInvoiceService invoiceService) : ApiControllerBase
{
    [HttpGet]
    public async Task<IActionResult> List(
        [FromQuery] Guid? studentId,
        [FromQuery] string? status,
        [FromQuery] int? month,
        [FromQuery] int? year,
        [FromQuery] string? search,
        [FromQuery] int? page,
        [FromQuery] int? pageSize,
        CancellationToken cancellationToken)
    {
        var result = await invoiceService.ListPagedAsync(
            studentId,
            status,
            month,
            year,
            search,
            page,
            pageSize,
            cancellationToken);

        if (!result.IsSuccess)
        {
            return FromResult(result);
        }

        Response.Headers["X-Total-Count"] = result.Value!.TotalCount.ToString();
        Response.Headers["X-Page"] = result.Value.Page.ToString();
        Response.Headers["X-Page-Size"] = result.Value.PageSize.ToString();
        return Ok(result.Value.Items);
    }

    [HttpPost("standalone")]
    public async Task<IActionResult> CreateStandalone(
        [FromBody] CreateStandaloneInvoiceRequest request,
        CancellationToken cancellationToken)
    {
        var result = await invoiceService.CreateStandaloneAsync(request, cancellationToken);
        return FromResult(result);
    }

    [HttpPost("{id:guid}/pay-manual")]
    public async Task<IActionResult> PayManual(
        Guid id,
        [FromBody] ManualPayInvoiceRequest request,
        CancellationToken cancellationToken)
    {
        var result = await invoiceService.MarkAsPaidManuallyAsync(id, request, cancellationToken);
        return FromResult(result);
    }

    [HttpPost("{id:guid}/waive")]
    public async Task<IActionResult> Waive(
        Guid id,
        [FromBody] WaiveInvoiceRequest request,
        CancellationToken cancellationToken)
    {
        var result = await invoiceService.WaiveAsync(id, request, cancellationToken);
        return FromResult(result);
    }

    [HttpPost("{id:guid}/sync-gateway")]
    public async Task<IActionResult> SyncGateway(
        Guid id,
        CancellationToken cancellationToken)
    {
        var result = await invoiceService.SyncWithGatewayAsync(id, cancellationToken);
        return FromResult(result);
    }
}
