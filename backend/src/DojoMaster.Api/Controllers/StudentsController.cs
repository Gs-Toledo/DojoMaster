using DojoMaster.Services.DTOs;
using DojoMaster.Services.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace DojoMaster.Api.Controllers;

public sealed class StudentsController(
    IEnrollmentService enrollmentService,
    IStudentService studentService) : ApiControllerBase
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

    [HttpGet("/api/students")]
    [Authorize(Policy = "AdminOnly")]
    public async Task<IActionResult> List(CancellationToken cancellationToken)
    {
        var result = await studentService.ListStudentsAsync(cancellationToken);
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
