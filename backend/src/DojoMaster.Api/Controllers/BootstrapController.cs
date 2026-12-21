using DojoMaster.Api.Configuration;
using DojoMaster.Services.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace DojoMaster.Api.Controllers;

[Route("api/bootstrap")]
public sealed class BootstrapController(IBootstrapService bootstrapService) : ApiControllerBase
{
    [HttpPost("admin")]
    [AllowAnonymous]
    [EnableRateLimiting(RateLimitingSetup.AuthResetPolicy)]
    public async Task<IActionResult> BootstrapAdmin(
        [FromHeader(Name = "X-Bootstrap-Token")] string? bootstrapToken,
        [FromBody] BootstrapAdminRequest request,
        CancellationToken cancellationToken)
    {
        var result = await bootstrapService.BootstrapFirstAdminAsync(bootstrapToken, request, cancellationToken);
        return FromResult(result);
    }
}
