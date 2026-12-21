using DojoMaster.Api.Configuration;
using DojoMaster.Services.DTOs;
using DojoMaster.Services.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace DojoMaster.Api.Controllers;

[Route("api/platform")]
public sealed class PlatformController(IPlatformService platformService) : ApiControllerBase
{
    [HttpPost("bootstrap")]
    [AllowAnonymous]
    [EnableRateLimiting(RateLimitingSetup.AuthResetPolicy)]
    public async Task<IActionResult> BootstrapSuperAdmin(
        [FromHeader(Name = "X-Bootstrap-Token")] string? bootstrapToken,
        [FromBody] PlatformBootstrapRequest request,
        CancellationToken cancellationToken)
    {
        var result = await platformService.BootstrapSuperAdminAsync(bootstrapToken, request, cancellationToken);
        return FromResult(result);
    }

    [HttpPost("auth/login")]
    [AllowAnonymous]
    [EnableRateLimiting(RateLimitingSetup.AuthLoginPolicy)]
    public async Task<IActionResult> Login(
        [FromBody] PlatformLoginRequest request,
        CancellationToken cancellationToken)
    {
        var result = await platformService.LoginAsync(request, cancellationToken);
        return FromResult(result);
    }

    [HttpGet("academies")]
    [Authorize(Policy = "PlatformAdminOnly")]
    public async Task<IActionResult> ListAcademies(CancellationToken cancellationToken)
    {
        var result = await platformService.ListAcademiesAsync(cancellationToken);
        return FromResult(result);
    }

    [HttpPost("academies")]
    [Authorize(Policy = "PlatformAdminOnly")]
    public async Task<IActionResult> CreateAcademy(
        [FromBody] PlatformCreateAcademyRequest request,
        CancellationToken cancellationToken)
    {
        var result = await platformService.CreateAcademyWithManagerAsync(request, cancellationToken);
        return FromResult(result);
    }

    [HttpPatch("academies/{id:guid}/status")]
    [Authorize(Policy = "PlatformAdminOnly")]
    public async Task<IActionResult> UpdateAcademyStatus(
        Guid id,
        [FromBody] UpdateAcademyStatusRequest request,
        CancellationToken cancellationToken)
    {
        var result = await platformService.UpdateAcademyStatusAsync(id, request, cancellationToken);
        return FromResult(result);
    }
}
