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

public sealed record UpdateBrandingRequest(
    string? Name,
    string? AddressDisplay,
    string? LogoUrl,
    string? IconUrl,
    string? WatermarkUrl,
    string? BannerUrl,
    string? PrimaryColor,
    string? SecondaryColor);

public static class AcademyEndpoints
{
    public static IEndpointRouteBuilder MapAcademyEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet("/api/public/academies/{slug}/branding", async (
            string slug,
            AppDbContext db,
            CancellationToken cancellationToken) =>
        {
            var normalizedSlug = slug.Trim().ToLowerInvariant();

            var branding = await db.Academies
                .AsNoTracking()
                .Where(a => a.Slug == normalizedSlug)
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

        app.MapPut("/api/academies/me/branding", async (
            UpdateBrandingRequest request,
            ITenantContext tenantContext,
            AppDbContext db,
            CancellationToken cancellationToken) =>
        {
            if (tenantContext.AcademyId is null)
            {
                return Results.Json(
                    new ApiError("FORBIDDEN", "Você não tem permissão para acessar este recurso."),
                    statusCode: StatusCodes.Status403Forbidden);
            }

            var academy = await db.Academies
                .FirstOrDefaultAsync(a => a.Id == tenantContext.AcademyId.Value, cancellationToken);

            if (academy is null)
            {
                return Results.NotFound(new ApiError("ACADEMY_NOT_FOUND", "Academia não encontrada."));
            }

            if (!string.IsNullOrWhiteSpace(request.Name))
            {
                academy.Name = request.Name.Trim();
            }

            if (request.AddressDisplay is not null)
            {
                academy.AddressDisplay = request.AddressDisplay.Trim();
            }

            if (request.LogoUrl is not null)
            {
                academy.LogoUrl = request.LogoUrl.Trim();
            }

            if (request.IconUrl is not null)
            {
                academy.IconUrl = request.IconUrl.Trim();
            }

            if (request.WatermarkUrl is not null)
            {
                academy.WatermarkUrl = request.WatermarkUrl.Trim();
            }

            if (request.BannerUrl is not null)
            {
                academy.BannerUrl = request.BannerUrl.Trim();
            }

            if (!string.IsNullOrWhiteSpace(request.PrimaryColor))
            {
                academy.PrimaryColor = request.PrimaryColor.Trim();
            }

            if (!string.IsNullOrWhiteSpace(request.SecondaryColor))
            {
                academy.SecondaryColor = request.SecondaryColor.Trim();
            }

            await db.SaveChangesAsync(cancellationToken);

            var dto = new AcademyBrandingDto(
                academy.Id,
                academy.Name,
                academy.Slug,
                academy.AddressDisplay,
                academy.LogoUrl,
                academy.IconUrl,
                academy.WatermarkUrl,
                academy.BannerUrl,
                academy.PrimaryColor,
                academy.SecondaryColor);

            return Results.Ok(dto);
        })
        .RequireAuthorization("AdminOnly")
        .WithName("UpdateAcademyBranding");

        return app;
    }
}
