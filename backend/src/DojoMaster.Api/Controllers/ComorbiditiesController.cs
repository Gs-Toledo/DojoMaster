using DojoMaster.Services.DTOs;
using DojoMaster.Services.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace DojoMaster.Api.Controllers;

[Authorize(Policy = "TeacherOrAdmin")]
[Route("api/students/{studentId:guid}/comorbidities")]
public sealed class ComorbiditiesController(IComorbidityService comorbidityService) : ApiControllerBase
{
    [HttpPost]
    public async Task<IActionResult> Create(
        Guid studentId,
        [FromBody] CreateComorbidityRequest request,
        CancellationToken cancellationToken)
    {
        var result = await comorbidityService.CreateAsync(studentId, request, cancellationToken);
        return FromResult(result);
    }

    [HttpPut("{flagId:guid}")]
    public async Task<IActionResult> Update(
        Guid studentId,
        Guid flagId,
        [FromBody] UpdateComorbidityRequest request,
        CancellationToken cancellationToken)
    {
        var result = await comorbidityService.UpdateAsync(studentId, flagId, request, cancellationToken);
        return FromResult(result);
    }

    [HttpDelete("{flagId:guid}")]
    public async Task<IActionResult> Delete(
        Guid studentId,
        Guid flagId,
        CancellationToken cancellationToken)
    {
        var result = await comorbidityService.DeleteAsync(studentId, flagId, cancellationToken);
        return FromResult(result);
    }
}
