using DojoMaster.Services.DTOs;
using DojoMaster.Services.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace DojoMaster.Api.Controllers;

[Route("api/teachers")]
public sealed class TeachersController(ITeacherService teacherService) : ApiControllerBase
{
    [HttpPost]
    [Authorize(Policy = "AdminOnly")]
    public async Task<IActionResult> Create(
        [FromBody] CreateTeacherRequest request,
        CancellationToken cancellationToken)
    {
        var result = await teacherService.CreateTeacherAsync(request, cancellationToken);
        return FromResult(result);
    }

    [HttpGet]
    [Authorize(Policy = "Authenticated")]
    public async Task<IActionResult> List(CancellationToken cancellationToken)
    {
        var result = await teacherService.ListTeachersAsync(cancellationToken);
        return FromResult(result);
    }

    [HttpPut("{id:guid}")]
    [Authorize(Policy = "AdminOnly")]
    public async Task<IActionResult> Update(
        Guid id,
        [FromBody] UpdateTeacherRequest request,
        CancellationToken cancellationToken)
    {
        var result = await teacherService.UpdateTeacherAsync(id, request, cancellationToken);
        return FromResult(result);
    }
}
