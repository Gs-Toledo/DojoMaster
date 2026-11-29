using DojoMaster.Domain.Entities;
using DojoMaster.Services.Abstractions;
using DojoMaster.Services.Abstractions.Repositories;
using DojoMaster.Services.Common;
using DojoMaster.Services.DTOs;

namespace DojoMaster.Services.Services;

public interface IAuthService
{
    Task<ServiceResult<AuthTokenResponse>> LoginAsync(
        LoginRequest request,
        CancellationToken ct = default);

    Task<ServiceResult<AuthTokenResponse>> RefreshAsync(
        RefreshRequest request,
        CancellationToken ct = default);

    Task<ServiceResult<CurrentUserDto>> GetCurrentUserAsync(
        CancellationToken ct = default);

    Task<ServiceResult<CurrentUserDto>> UpdateProfileAsync(
        UpdateProfileRequest request,
        CancellationToken ct = default);
}

public sealed class AuthService(
    ITenantContext tenantContext,
    IAcademyRepository academyRepository,
    IUserRepository userRepository,
    IJwtTokenService tokenService,
    IUnitOfWork unitOfWork) : IAuthService
{
    private static string SanitizeInput(string? raw)
    {
        if (string.IsNullOrEmpty(raw))
        {
            return string.Empty;
        }

        var cleaned = new string(raw
            .Where(c => !char.IsControl(c) && c != '\u200B' && c != '\u200C' && c != '\u200D' && c != '\uFEFF')
            .ToArray());
        return cleaned.Trim();
    }

    public async Task<ServiceResult<AuthTokenResponse>> LoginAsync(
        LoginRequest request,
        CancellationToken ct = default)
    {
        var normalizedSlug = SanitizeInput(request.AcademySlug).ToLowerInvariant();
        var normalizedIdentifier = SanitizeInput(request.Identifier);
        var sanitizedPassword = SanitizeInput(request.Password);

        if (string.IsNullOrWhiteSpace(normalizedSlug)
            || string.IsNullOrWhiteSpace(normalizedIdentifier)
            || string.IsNullOrEmpty(sanitizedPassword))
        {
            return ServiceResult<AuthTokenResponse>.Unauthorized(
                "INVALID_CREDENTIALS",
                "Credenciais inválidas.");
        }

        var academy = await academyRepository.GetBySlugIgnoreFiltersNoTrackingAsync(normalizedSlug, ct);
        if (academy is null)
        {
            return ServiceResult<AuthTokenResponse>.Unauthorized(
                "INVALID_CREDENTIALS",
                "Credenciais inválidas.");
        }

        User? user;
        if (normalizedIdentifier.Contains('@'))
        {
            var emailLower = normalizedIdentifier.Replace(" ", string.Empty).ToLowerInvariant();
            user = await userRepository.GetActiveByEmailNoTrackingAsync(academy.Id, emailLower, ct);
        }
        else
        {
            var cpfDigits = new string(normalizedIdentifier.Where(char.IsDigit).ToArray());
            user = cpfDigits.Length == 11
                ? await userRepository.GetActiveByCpfNoTrackingAsync(academy.Id, cpfDigits, normalizedIdentifier, ct)
                : null;
        }

        if (user is null || !BCrypt.Net.BCrypt.Verify(sanitizedPassword, user.PasswordHash))
        {
            return ServiceResult<AuthTokenResponse>.Unauthorized(
                "INVALID_CREDENTIALS",
                "Credenciais inválidas.");
        }

        var tokens = await tokenService.IssueTokensAsync(user, ct);
        return ServiceResult<AuthTokenResponse>.Ok(tokens);
    }

    public async Task<ServiceResult<AuthTokenResponse>> RefreshAsync(
        RefreshRequest request,
        CancellationToken ct = default)
    {
        var tokens = await tokenService.RefreshAsync(request.RefreshToken, ct);
        if (tokens is null)
        {
            return ServiceResult<AuthTokenResponse>.Unauthorized(
                "INVALID_REFRESH_TOKEN",
                "Token de atualização inválido ou expirado.");
        }

        return ServiceResult<AuthTokenResponse>.Ok(tokens);
    }

    public async Task<ServiceResult<CurrentUserDto>> GetCurrentUserAsync(
        CancellationToken ct = default)
    {
        if (tenantContext.UserId is not Guid userId || tenantContext.AcademyId is not Guid academyId)
        {
            return ServiceResult<CurrentUserDto>.UnauthorizedEmpty();
        }

        var user = await userRepository.GetActiveByIdNoTrackingAsync(userId, academyId, ct);
        if (user is null)
        {
            return ServiceResult<CurrentUserDto>.UnauthorizedEmpty();
        }

        var dto = ToCurrentUserDto(user);
        return ServiceResult<CurrentUserDto>.Ok(dto);
    }

    public async Task<ServiceResult<CurrentUserDto>> UpdateProfileAsync(
        UpdateProfileRequest request,
        CancellationToken ct = default)
    {
        if (tenantContext.UserId is not Guid userId || tenantContext.AcademyId is not Guid academyId)
        {
            return ServiceResult<CurrentUserDto>.UnauthorizedEmpty();
        }

        var user = await userRepository.GetByIdAndAcademyAsync(userId, academyId, ct);
        if (user is null || !user.IsActive)
        {
            return ServiceResult<CurrentUserDto>.UnauthorizedEmpty();
        }

        if (request.FullName is not null)
        {
            var trimmedName = SanitizeInput(request.FullName);
            if (!string.IsNullOrWhiteSpace(trimmedName))
            {
                user.FullName = trimmedName;
            }
        }

        if (request.PhoneWhatsapp is not null)
        {
            user.PhoneWhatsapp = SanitizeInput(request.PhoneWhatsapp);
        }

        if (request.AvatarUrl is not null)
        {
            var trimmedAvatar = SanitizeInput(request.AvatarUrl);
            user.AvatarUrl = string.IsNullOrWhiteSpace(trimmedAvatar) ? null : trimmedAvatar;
        }

        if (!string.IsNullOrEmpty(request.NewPassword))
        {
            var sanitizedCurrent = SanitizeInput(request.CurrentPassword);
            var sanitizedNew = SanitizeInput(request.NewPassword);

            if (string.IsNullOrEmpty(sanitizedCurrent)
                || !BCrypt.Net.BCrypt.Verify(sanitizedCurrent, user.PasswordHash))
            {
                return ServiceResult<CurrentUserDto>.BadRequest(
                    "INVALID_CURRENT_PASSWORD",
                    "A senha atual informada está incorreta.");
            }

            if (sanitizedNew.Length < 6)
            {
                return ServiceResult<CurrentUserDto>.BadRequest(
                    "PASSWORD_TOO_SHORT",
                    "A nova senha deve ter pelo menos 6 caracteres.");
            }

            user.PasswordHash = BCrypt.Net.BCrypt.HashPassword(sanitizedNew);
        }

        await unitOfWork.SaveChangesAsync(ct);

        return ServiceResult<CurrentUserDto>.Ok(ToCurrentUserDto(user));
    }

    private static CurrentUserDto ToCurrentUserDto(User user) =>
        new(
            user.Id,
            user.AcademyId,
            user.Email,
            user.Cpf,
            user.Role.ToString(),
            user.FullName,
            user.PhoneWhatsapp,
            user.AvatarUrl);
}
