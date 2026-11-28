using DojoMaster.Services.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace DojoMaster.Api.Controllers;

[Route("api/dashboard")]
[Authorize(Policy = "AdminOnly")]
public sealed class DashboardController(IDashboardService dashboardService) : ApiControllerBase
{
    [HttpGet("financial")]
    public async Task<IActionResult> GetFinancial(
        [FromQuery] int? year,
        [FromQuery] int? month,
        CancellationToken cancellationToken)
    {
        var result = await dashboardService.GetFinancialDashboardAsync(year, month, cancellationToken);
        return FromResult(result);
    }

    [HttpGet("students")]
    public async Task<IActionResult> GetStudents(CancellationToken cancellationToken)
    {
        var result = await dashboardService.GetStudentsDashboardAsync(cancellationToken);
        return FromResult(result);
    }
}
