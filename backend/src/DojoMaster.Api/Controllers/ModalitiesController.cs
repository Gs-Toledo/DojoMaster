using DojoMaster.Services.DTOs;
using DojoMaster.Services.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace DojoMaster.Api.Controllers;

[Route("api/modalities")]
public sealed class ModalitiesController(IModalityService modalityService) : ApiControllerBase
{
    [HttpGet("/api/public/academies/{slug}/modalities")]
    [AllowAnonymous]
    public async Task<IActionResult> ListPublic(string slug, CancellationToken cancellationToken)
    {
        var result = await modalityService.ListPublicModalitiesBySlugAsync(slug, cancellationToken);
        return FromResult(result);
    }

    [HttpGet]
    [Authorize(Policy = "Authenticated")]
    public async Task<IActionResult> List(CancellationToken cancellationToken)
    {
        var result = await modalityService.ListModalitiesAsync(cancellationToken);
        return FromResult(result);
    }

    [HttpPost]
    [Authorize(Policy = "AdminOnly")]
    public async Task<IActionResult> Create(
        [FromBody] CreateModalityRequest request,
        CancellationToken cancellationToken)
    {
        var result = await modalityService.CreateModalityAsync(request, cancellationToken);
        return FromResult(result);
    }
}
