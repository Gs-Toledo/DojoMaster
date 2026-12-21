namespace DojoMaster.Services.DTOs;

public sealed record LoginRequest(string AcademySlug, string Identifier, string Password);

public sealed record RefreshRequest(string RefreshToken);

public sealed record AuthTokenResponse(string AccessToken, string RefreshToken, DateTime ExpiresAtUtc);

public sealed record CurrentUserDto(
    Guid Id,
    Guid? AcademyId,
    string Email,
    string? Cpf,
    string Role,
    string? FullName = null,
    string? PhoneWhatsapp = null,
    string? AvatarUrl = null,
    bool MustChangePassword = false);

public sealed record ChangeInitialPasswordRequest(
    string CurrentPassword,
    string NewPassword);

public sealed record UpdateProfileRequest(
    string? FullName,
    string? PhoneWhatsapp,
    string? AvatarUrl,
    string? CurrentPassword = null,
    string? NewPassword = null);

public sealed record ForgotPasswordRequest(
    string AcademySlug,
    string Identifier);

public sealed record ResetPasswordRequest(
    string Token,
    string NewPassword);

public sealed record MessageResponse(string Message);
