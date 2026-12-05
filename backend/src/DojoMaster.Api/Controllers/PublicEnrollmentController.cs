using DojoMaster.Api.Configuration;
using DojoMaster.Services.DTOs;
using DojoMaster.Services.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace DojoMaster.Api.Controllers;

public sealed class PublicEnrollmentController(IEnrollmentService enrollmentService) : ApiControllerBase
{
    [HttpPost("/api/public/academies/{slug}/enroll")]
    [AllowAnonymous]
    [EnableRateLimiting(RateLimitingSetup.PublicEndpointsPolicy)]
    public async Task<IActionResult> Enroll(
        string slug,
        [FromBody] EnrollStudentRequest request,
        CancellationToken cancellationToken)
    {
        var result = await enrollmentService.EnrollPublicBySlugAsync(
            slug,
            request,
            ResolveClientIp(),
            cancellationToken);

        return FromResult(result);
    }
}
