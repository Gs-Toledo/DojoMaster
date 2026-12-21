using DojoMaster.Domain.Entities;
using DojoMaster.Services.Abstractions;
using DojoMaster.Services.Abstractions.Repositories;
using DojoMaster.Services.Common;
using DojoMaster.Services.DTOs;

namespace DojoMaster.Services.Services;

public interface IAcademyService
{
    Task<ServiceResult<IReadOnlyList<AcademyBrandingDto>>> ListPublicAcademiesAsync(
        CancellationToken ct = default);

    Task<ServiceResult<AcademyBrandingDto>> GetPublicBrandingBySlugAsync(
        string slug,
        CancellationToken ct = default);

    Task<ServiceResult<AcademyBrandingDto>> UpdateCurrentAcademyBrandingAsync(
        UpdateBrandingRequest request,
        CancellationToken ct = default);
}

public sealed class AcademyService(
    ITenantContext tenantContext,
    IAcademyRepository academyRepository,
    IUnitOfWork unitOfWork) : IAcademyService
{
    public async Task<ServiceResult<IReadOnlyList<AcademyBrandingDto>>> ListPublicAcademiesAsync(
        CancellationToken ct = default)
    {
        var academies = await academyRepository.ListAllIgnoreFiltersNoTrackingAsync(ct);
        var dtos = academies.Where(a => a.IsActive).Select(ToBrandingDto).ToList();
        return ServiceResult<IReadOnlyList<AcademyBrandingDto>>.Ok(dtos);
    }

    public async Task<ServiceResult<AcademyBrandingDto>> GetPublicBrandingBySlugAsync(
        string slug,
        CancellationToken ct = default)
    {
        var normalizedSlug = slug.Trim().ToLowerInvariant();
        var academy = await academyRepository.GetBySlugIgnoreFiltersNoTrackingAsync(normalizedSlug, ct);

        if (academy is null)
        {
            return ServiceResult<AcademyBrandingDto>.NotFound(
                "ACADEMY_NOT_FOUND",
                "Academia não encontrada.");
        }

        return ServiceResult<AcademyBrandingDto>.Ok(ToBrandingDto(academy));
    }

    public async Task<ServiceResult<AcademyBrandingDto>> UpdateCurrentAcademyBrandingAsync(
        UpdateBrandingRequest request,
        CancellationToken ct = default)
    {
        if (tenantContext.AcademyId is not Guid academyId)
        {
            return ServiceResult<AcademyBrandingDto>.Forbidden();
        }

        var academy = await academyRepository.GetByIdAsync(academyId, ct);
        if (academy is null)
        {
            return ServiceResult<AcademyBrandingDto>.NotFound(
                "ACADEMY_NOT_FOUND",
                "Academia não encontrada.");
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

        await unitOfWork.SaveChangesAsync(ct);

        return ServiceResult<AcademyBrandingDto>.Ok(ToBrandingDto(academy));
    }

    private static AcademyBrandingDto ToBrandingDto(Academy academy) =>
        new(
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
}
