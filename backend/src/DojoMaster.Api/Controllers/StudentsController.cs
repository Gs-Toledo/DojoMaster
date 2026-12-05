using DojoMaster.Services.DTOs;
using DojoMaster.Services.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace DojoMaster.Api.Controllers;

public sealed class StudentsController(
    IEnrollmentService enrollmentService,
    IStudentService studentService,
    IStudentImportService studentImportService) : ApiControllerBase
{
    [HttpPost("/api/students")]
    [Authorize(Policy = "AdminOnly")]
    public async Task<IActionResult> Create(
        [FromBody] EnrollStudentRequest request,
        CancellationToken cancellationToken)
    {
        var result = await enrollmentService.EnrollByAdminAsync(
            request,
            ResolveClientIp(),
            cancellationToken);

        return FromResult(result);
    }

    [HttpPost("/api/students/quick")]
    [Authorize(Policy = "AdminOnly")]
    public async Task<IActionResult> QuickCreate(
        [FromBody] QuickCreateStudentRequest request,
        CancellationToken cancellationToken)
    {
        var result = await studentService.QuickCreateStudentAsync(request, cancellationToken);
        return FromResult(result);
    }

    [HttpGet("/api/students/import-template")]
    [Authorize(Policy = "AdminOnly")]
    public async Task<IActionResult> DownloadImportTemplate(CancellationToken cancellationToken)
    {
        var result = await studentImportService.GenerateTemplateAsync(cancellationToken);
        if (!result.IsSuccess)
        {
            return FromResult(result);
        }

        return File(
            result.Value!,
            "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
            "template-importacao-alunos.xlsx");
    }

    [HttpPost("/api/students/import")]
    [Authorize(Policy = "AdminOnly")]
    [RequestSizeLimit(5 * 1024 * 1024)]
    public async Task<IActionResult> ImportFromExcel(
        IFormFile? file,
        [FromQuery] bool dryRun = true,
        CancellationToken cancellationToken = default)
    {
        if (file is null || file.Length == 0)
        {
            return BadRequest(new DojoMaster.Services.Common.ApiError(
                "INVALID_EXCEL_FILE",
                "Envie um arquivo Excel (.xlsx) não vazio."));
        }

        if (file.Length > 5 * 1024 * 1024)
        {
            return BadRequest(new DojoMaster.Services.Common.ApiError(
                "FILE_TOO_LARGE",
                "O arquivo excede o limite máximo de 5 MB."));
        }

        await using var stream = file.OpenReadStream();
        var result = await studentImportService.ImportAsync(stream, file.FileName, dryRun, cancellationToken);
        return FromResult(result);
    }

    [HttpGet("/api/students")]
    [Authorize(Policy = "AdminOnly")]
    public async Task<IActionResult> List(
        [FromQuery] string? search,
        [FromQuery] string? status,
        [FromQuery] bool? isExempt,
        [FromQuery] int? page,
        [FromQuery] int? pageSize,
        CancellationToken cancellationToken)
    {
        var result = await studentService.ListStudentsPagedAsync(
            search,
            status,
            isExempt,
            page,
            pageSize,
            cancellationToken);

        if (!result.IsSuccess)
        {
            return FromResult(result);
        }

        Response.Headers["X-Total-Count"] = result.Value!.TotalCount.ToString();
        Response.Headers["X-Page"] = result.Value.Page.ToString();
        Response.Headers["X-Page-Size"] = result.Value.PageSize.ToString();
        return Ok(result.Value.Items);
    }

    [HttpPut("/api/students/{id:guid}")]
    [Authorize(Policy = "AdminOnly")]
    public async Task<IActionResult> Update(
        Guid id,
        [FromBody] UpdateStudentRequest request,
        CancellationToken cancellationToken)
    {
        var result = await studentService.UpdateStudentAsync(id, request, cancellationToken);
        return FromResult(result);
    }

    [HttpGet("/api/students/{id:guid}")]
    [Authorize(Policy = "Authenticated")]
    public async Task<IActionResult> GetById(Guid id, CancellationToken cancellationToken)
    {
        var result = await studentService.GetStudentByIdAsync(id, cancellationToken);
        return FromResult(result);
    }

    [HttpPut("/api/students/{id:guid}/teachers")]
    [Authorize(Policy = "AdminOnly")]
    public async Task<IActionResult> UpdateTeachers(
        Guid id,
        [FromBody] UpdateStudentTeachersRequest request,
        CancellationToken cancellationToken)
    {
        var result = await studentService.UpdateStudentTeachersAsync(id, request, cancellationToken);
        return FromResult(result);
    }

    [HttpPatch("/api/students/{id:guid}/status")]
    [Authorize(Policy = "AdminOnly")]
    public async Task<IActionResult> UpdateStatus(
        Guid id,
        [FromBody] UpdateStudentStatusRequest request,
        CancellationToken cancellationToken)
    {
        var result = await studentService.UpdateStudentStatusAsync(id, request, cancellationToken);
        return FromResult(result);
    }

    [HttpPost("/api/students/{id:guid}/medical-certificate")]
    [Authorize(Policy = "Authenticated")]
    public async Task<IActionResult> UploadMedicalCertificate(
        Guid id,
        [FromBody] UploadMedicalCertificateRequest request,
        CancellationToken cancellationToken)
    {
        var result = await studentService.UploadMedicalCertificateAsync(id, request, cancellationToken);
        return FromResult(result);
    }

    [HttpPatch("/api/students/{id:guid}/medical-certificate/review")]
    [Authorize(Policy = "AdminOnly")]
    public async Task<IActionResult> ReviewMedicalCertificate(
        Guid id,
        [FromBody] MedicalCertificateReviewRequest request,
        CancellationToken cancellationToken)
    {
        var result = await studentService.ReviewMedicalCertificateAsync(id, request, cancellationToken);
        return FromResult(result);
    }

    [HttpGet("/api/me/profiles")]
    [Authorize(Policy = "Authenticated")]
    public async Task<IActionResult> GetMyProfiles(CancellationToken cancellationToken)
    {
        var result = await studentService.GetMyProfilesAsync(cancellationToken);
        return FromResult(result);
    }

    [HttpGet("/api/teacher/students")]
    [Authorize(Policy = "TeacherOrAdmin")]
    public async Task<IActionResult> GetTeacherStudents(
        [FromQuery] bool? hasComorbidity,
        [FromQuery] bool? medicalCertPending,
        [FromQuery] string? status,
        [FromQuery] string? financialStatus,
        CancellationToken cancellationToken)
    {
        var result = await studentService.GetTeacherStudentsAsync(
            hasComorbidity,
            medicalCertPending,
            status,
            financialStatus,
            cancellationToken);

        return FromResult(result);
    }
}
