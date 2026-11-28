using DojoMaster.Services.DTOs;
using DojoMaster.Services.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace DojoMaster.Api.Controllers;

[Route("api/plans")]
[Authorize(Policy = "AdminOnly")]
public sealed class PlansController(IPlanService planService) : ApiControllerBase
{
    [HttpPost]
    public async Task<IActionResult> Create(
        [FromBody] CreatePlanRequest request,
        CancellationToken cancellationToken)
    {
        var result = await planService.CreateAsync(request, cancellationToken);
        return FromResult(result);
    }

    [HttpGet]
    public async Task<IActionResult> List(CancellationToken cancellationToken)
    {
        var result = await planService.ListAsync(cancellationToken);
        return FromResult(result);
    }

    [HttpPut("{id:guid}")]
    public async Task<IActionResult> Update(
        Guid id,
        [FromBody] UpdatePlanRequest request,
        CancellationToken cancellationToken)
    {
        var result = await planService.UpdateAsync(id, request, cancellationToken);
        return FromResult(result);
    }
}
