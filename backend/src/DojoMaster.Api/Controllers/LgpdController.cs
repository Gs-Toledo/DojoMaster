using DojoMaster.Services.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace DojoMaster.Api.Controllers;

[Authorize(Policy = "Authenticated")]
[Route("api/lgpd/students/{id:guid}")]
public sealed class LgpdController(ILgpdService lgpdService) : ApiControllerBase
{
    [HttpPost("delete")]
    public async Task<IActionResult> DeleteStudent(Guid id, CancellationToken cancellationToken)
    {
        var result = await lgpdService.RequestDeleteStudentAsync(id, cancellationToken);
        return FromResult(result);
    }

    [HttpGet("export")]
    public async Task<IActionResult> ExportStudent(Guid id, CancellationToken cancellationToken)
    {
        var result = await lgpdService.RequestExportStudentAsync(id, cancellationToken);
        return FromResult(result);
    }
}
