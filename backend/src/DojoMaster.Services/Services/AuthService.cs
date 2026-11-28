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
}

public sealed class AuthService(
    ITenantContext tenantContext,
    IAcademyRepository academyRepository,
    IUserRepository userRepository,
    IJwtTokenService tokenService) : IAuthService
{
    public async Task<ServiceResult<AuthTokenResponse>> LoginAsync(
        LoginRequest request,
        CancellationToken ct = default)
    {
        var normalizedSlug = request.AcademySlug?.Trim().ToLowerInvariant();
        var normalizedIdentifier = request.Identifier?.Trim();

        if (string.IsNullOrWhiteSpace(normalizedSlug)
            || string.IsNullOrWhiteSpace(normalizedIdentifier)
            || string.IsNullOrEmpty(request.Password))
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
            var emailLower = normalizedIdentifier.ToLowerInvariant();
            user = await userRepository.GetActiveByEmailNoTrackingAsync(academy.Id, emailLower, ct);
        }
        else
        {
            var cpfDigits = new string(normalizedIdentifier.Where(char.IsDigit).ToArray());
            user = cpfDigits.Length == 11
                ? await userRepository.GetActiveByCpfNoTrackingAsync(academy.Id, cpfDigits, normalizedIdentifier, ct)
                : null;
        }

        if (user is null || !BCrypt.Net.BCrypt.Verify(request.Password, user.PasswordHash))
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

        var dto = new CurrentUserDto(
            user.Id,
            user.AcademyId,
            user.Email,
            user.Cpf,
            user.Role.ToString());

        return ServiceResult<CurrentUserDto>.Ok(dto);
    }
}
