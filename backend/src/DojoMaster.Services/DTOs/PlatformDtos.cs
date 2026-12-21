namespace DojoMaster.Services.DTOs;

public sealed record PlatformBootstrapRequest(
    string FullName,
    string Email,
    string Password);

public sealed record PlatformLoginRequest(
    string Email,
    string Password);

public sealed record PlatformAdminResponse(
    Guid UserId,
    string FullName,
    string Email);

public sealed record PlatformAcademyDto(
    Guid Id,
    string Name,
    string Slug,
    bool IsActive,
    string PrimaryColor,
    string SecondaryColor,
    DateTime CreatedAtUtc);

public sealed record PlatformCreateAcademyRequest(
    string Name,
    string Slug,
    string ManagerFullName,
    string ManagerEmail,
    string? ManagerPhoneWhatsapp = null,
    string? PrimaryColor = null,
    string? SecondaryColor = null);

public sealed record PlatformCreateAcademyResponse(
    PlatformAcademyDto Academy,
    Guid ManagerUserId,
    string ManagerEmail,
    string TemporaryPassword);

public sealed record UpdateAcademyStatusRequest(bool IsActive);
