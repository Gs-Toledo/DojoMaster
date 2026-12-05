using DojoMaster.Services.DTOs;
using DojoMaster.Services.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace DojoMaster.Api.Controllers;

[Route("api/subscriptions")]
[Authorize(Policy = "AdminOnly")]
public sealed class SubscriptionsController(ISubscriptionService subscriptionService) : ApiControllerBase
{
    [HttpPost]
    public async Task<IActionResult> Create(
        [FromBody] CreateSubscriptionRequest request,
        CancellationToken cancellationToken)
    {
        var result = await subscriptionService.CreateAsync(request, cancellationToken);
        return FromResult(result);
    }

    [HttpGet]
    public async Task<IActionResult> List(
        [FromQuery] Guid? studentId,
        CancellationToken cancellationToken)
    {
        var result = await subscriptionService.ListAsync(studentId, cancellationToken);
        return FromResult(result);
    }

    [HttpPut("{id:guid}")]
    public async Task<IActionResult> Update(
        Guid id,
        [FromBody] UpdateSubscriptionRequest request,
        CancellationToken cancellationToken)
    {
        var result = await subscriptionService.UpdateAsync(id, request, cancellationToken);
        return FromResult(result);
    }

    [HttpPost("{id:guid}/cancel")]
    public async Task<IActionResult> Cancel(
        Guid id,
        [FromBody] CancelSubscriptionRequest? request,
        CancellationToken cancellationToken)
    {
        var result = await subscriptionService.CancelAsync(id, request, cancellationToken);
        return FromResult(result);
    }
}
