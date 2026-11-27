using DojoMaster.Api.Common;
using DojoMaster.Api.Data;
using Microsoft.EntityFrameworkCore;

namespace DojoMaster.Api.Features.Students;

public static class PublicEnrollmentEndpoints
{
    public static IEndpointRouteBuilder MapPublicEnrollmentEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapPost("/api/public/academies/{slug}/enroll", async (
            string slug,
            EnrollStudentRequest request,
            HttpContext httpContext,
            AppDbContext db,
            IEnrollmentService enrollmentService,
            CancellationToken cancellationToken) =>
        {
            var normalizedSlug = slug.Trim().ToLowerInvariant();
            var academy = await db.Academies
                .IgnoreQueryFilters()
                .AsNoTracking()
                .FirstOrDefaultAsync(a => a.Slug == normalizedSlug, cancellationToken);

            if (academy is null)
            {
                return Results.NotFound(
                    new ApiError("ACADEMY_NOT_FOUND", "Academia não encontrada."));
            }

            var clientIp = ResolveClientIp(httpContext);
            var result = await enrollmentService.EnrollAsync(academy.Id, request, clientIp, cancellationToken);

            if (!result.IsSuccess)
            {
                return Results.Json(result.Error, statusCode: result.StatusCode);
            }

            return Results.Created($"/api/students/{result.Student!.Id}", result.Student);
        })
        .AllowAnonymous()
        .WithName("PublicEnrollStudent");

        return app;
    }

    internal static string? ResolveClientIp(HttpContext httpContext)
    {
        var forwarded = httpContext.Request.Headers["X-Forwarded-For"].FirstOrDefault();
        if (!string.IsNullOrWhiteSpace(forwarded))
        {
            return forwarded.Split(',')[0].Trim();
        }

        return httpContext.Connection.RemoteIpAddress?.ToString() ?? "127.0.0.1";
    }
}
