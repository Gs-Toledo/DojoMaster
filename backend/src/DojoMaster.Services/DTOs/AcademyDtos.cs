namespace DojoMaster.Services.DTOs;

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
