using DojoMaster.Services.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace DojoMaster.Api.Controllers;

public sealed class PdfController(IEnrollmentPdfService enrollmentPdfService) : ApiControllerBase
{
    [HttpGet("/api/students/{id:guid}/enrollment-pdf")]
    [Authorize(Policy = "Authenticated")]
    public async Task<IActionResult> GetEnrollmentPdf(Guid id, CancellationToken cancellationToken)
    {
        var result = await enrollmentPdfService.GenerateStudentEnrollmentPdfAsync(id, cancellationToken);
        if (!result.IsSuccess)
        {
            return FromResult(result);
        }

        return File(result.Value!.Content, "application/pdf", result.Value.FileName);
    }
}
