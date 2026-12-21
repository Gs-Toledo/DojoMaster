using DojoMaster.Services.DTOs;
using DojoMaster.Services.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace DojoMaster.Api.Controllers;

public sealed class AcademiesController(IAcademyService academyService) : ApiControllerBase
{
    [HttpGet("/api/public/academies")]
    [AllowAnonymous]
    public async Task<IActionResult> ListPublicAcademies(CancellationToken cancellationToken)
    {
        var result = await academyService.ListPublicAcademiesAsync(cancellationToken);
        if (result.IsSuccess)
        {
            Response.Headers.CacheControl = "public, max-age=300, stale-while-revalidate=600";
        }

        return FromResult(result);
    }

    [HttpGet("/api/public/academies/{slug}/branding")]
    [AllowAnonymous]
    public async Task<IActionResult> GetPublicBranding(string slug, CancellationToken cancellationToken)
    {
        var result = await academyService.GetPublicBrandingBySlugAsync(slug, cancellationToken);
        return FromResult(result);
    }

    [HttpPut("/api/academies/me/branding")]
    [Authorize(Policy = "AdminOnly")]
    public async Task<IActionResult> UpdateMyBranding(
        [FromBody] UpdateBrandingRequest request,
        CancellationToken cancellationToken)
    {
        var result = await academyService.UpdateCurrentAcademyBrandingAsync(request, cancellationToken);
        return FromResult(result);
    }
}
