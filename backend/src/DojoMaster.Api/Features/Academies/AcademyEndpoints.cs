using DojoMaster.Api.Common;
using DojoMaster.Api.Data;
using Microsoft.EntityFrameworkCore;

namespace DojoMaster.Api.Features.Academies;

public sealed record AcademyBrandingDto(
    Guid Id,
    string Name,
    string Slug,
    string? AddressDisplay,
    string? LogoUrl,
    string? IconUrl,
    string? WatermarkUrl,
    string? BannerUrl,
    string PrimaryColor,
    string SecondaryColor);

public static class AcademyEndpoints
{
    public static IEndpointRouteBuilder MapAcademyEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet("/api/public/academies/{slug}/branding", async (
            string slug,
            AppDbContext db,
            CancellationToken cancellationToken) =>
        {
            var branding = await db.Academies
                .AsNoTracking()
                .Where(a => a.Slug == slug)
                .Select(a => new AcademyBrandingDto(
                    a.Id,
                    a.Name,
                    a.Slug,
                    a.AddressDisplay,
                    a.LogoUrl,
                    a.IconUrl,
                    a.WatermarkUrl,
                    a.BannerUrl,
                    a.PrimaryColor,
                    a.SecondaryColor))
                .FirstOrDefaultAsync(cancellationToken);

            if (branding is null)
            {
                return Results.NotFound(new ApiError("ACADEMY_NOT_FOUND", "Academia não encontrada."));
            }

            return Results.Ok(branding);
        })
        .WithName("GetPublicAcademyBranding");

        return app;
    }
}
