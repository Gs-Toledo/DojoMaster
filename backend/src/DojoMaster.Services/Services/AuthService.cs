using System.Security.Cryptography;
using System.Text;
using DojoMaster.Domain.Entities;
using DojoMaster.Services.Abstractions;
using DojoMaster.Services.Abstractions.Repositories;
using DojoMaster.Services.Common;
using DojoMaster.Services.DTOs;
using Microsoft.Extensions.Configuration;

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

    Task<ServiceResult<MessageResponse>> ForgotPasswordAsync(
        ForgotPasswordRequest request,
        CancellationToken ct = default);

    Task<ServiceResult<MessageResponse>> ResetPasswordAsync(
        ResetPasswordRequest request,
        CancellationToken ct = default);

    Task<ServiceResult<AuthTokenResponse>> ChangeInitialPasswordAsync(
        ChangeInitialPasswordRequest request,
        CancellationToken ct = default);
}

public sealed class AuthService(
    ITenantContext tenantContext,
    IAcademyRepository academyRepository,
    IUserRepository userRepository,
    IJwtTokenService tokenService,
    IRefreshTokenRepository refreshTokenRepository,
    IPasswordResetTokenRepository passwordResetTokenRepository,
    IEmailSender emailSender,
    IConfiguration configuration,
    IUnitOfWork unitOfWork) : IAuthService
{
    private const string GenericForgotPasswordMessage =
        "Se os dados informados corresponderem a uma conta ativa, enviaremos as instruções de recuperação para o e-mail cadastrado.";

    private static string SanitizeInput(string? raw) => PasswordPolicy.Sanitize(raw);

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
        if (academy is null || !academy.IsActive)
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
        if (tenantContext.UserId is not Guid userId)
        {
            return ServiceResult<CurrentUserDto>.UnauthorizedEmpty();
        }

        User? user;
        if (tenantContext.AcademyId is Guid academyId)
        {
            user = await userRepository.GetActiveByIdNoTrackingAsync(userId, academyId, ct);
        }
        else if (string.Equals(tenantContext.Role, Domain.Enums.UserRole.SuperAdmin.ToString(), StringComparison.OrdinalIgnoreCase))
        {
            user = await userRepository.GetActiveSuperAdminByIdNoTrackingAsync(userId, ct);
        }
        else
        {
            return ServiceResult<CurrentUserDto>.UnauthorizedEmpty();
        }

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

    public async Task<ServiceResult<MessageResponse>> ForgotPasswordAsync(
        ForgotPasswordRequest request,
        CancellationToken ct = default)
    {
        var normalizedSlug = SanitizeInput(request.AcademySlug).ToLowerInvariant();
        var normalizedIdentifier = SanitizeInput(request.Identifier);

        if (string.IsNullOrWhiteSpace(normalizedSlug) || string.IsNullOrWhiteSpace(normalizedIdentifier))
        {
            return ServiceResult<MessageResponse>.Ok(new MessageResponse(GenericForgotPasswordMessage));
        }

        var academy = await academyRepository.GetBySlugIgnoreFiltersNoTrackingAsync(normalizedSlug, ct);
        if (academy is null)
        {
            return ServiceResult<MessageResponse>.Ok(new MessageResponse(GenericForgotPasswordMessage));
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

        if (user is null || string.IsNullOrWhiteSpace(user.Email))
        {
            return ServiceResult<MessageResponse>.Ok(new MessageResponse(GenericForgotPasswordMessage));
        }

        var now = DateTime.UtcNow;
        await passwordResetTokenRepository.InvalidateActiveByUserIdAsync(user.Id, now, ct);

        var rawToken = Convert.ToHexString(RandomNumberGenerator.GetBytes(32)).ToLowerInvariant();
        var tokenHash = HashToken(rawToken);
        var ttlMinutes = int.TryParse(configuration["Auth:PasswordResetTokenMinutes"], out var parsedTtl) && parsedTtl > 0
            ? parsedTtl
            : 30;

        passwordResetTokenRepository.Add(new PasswordResetToken
        {
            Id = Guid.NewGuid(),
            AcademyId = academy.Id,
            UserId = user.Id,
            TokenHash = tokenHash,
            ExpiresAtUtc = now.AddMinutes(ttlMinutes),
            CreatedAtUtc = now
        });

        await unitOfWork.SaveChangesAsync(ct);

        var webBaseUrl = (configuration["Email:PublicWebBaseUrl"] ?? "http://localhost:3000").TrimEnd('/');
        var resetUrl = $"{webBaseUrl}/redefinir-senha?token={Uri.EscapeDataString(rawToken)}";

        var textBody =
            $"Olá{(string.IsNullOrWhiteSpace(user.FullName) ? string.Empty : $" {user.FullName}")},\n\n" +
            $"Recebemos uma solicitação para redefinir sua senha na academia {academy.Name}.\n" +
            $"Acesse o link abaixo para criar uma nova senha (válido por {ttlMinutes} minutos):\n\n" +
            $"{resetUrl}\n\n" +
            "Se você não solicitou esta alteração, ignore este e-mail.";

        await emailSender.SendAsync(
            new EmailMessage(
                user.Email,
                $"Recuperação de senha — {academy.Name}",
                textBody),
            ct);

        return ServiceResult<MessageResponse>.Ok(new MessageResponse(GenericForgotPasswordMessage));
    }

    public async Task<ServiceResult<MessageResponse>> ResetPasswordAsync(
        ResetPasswordRequest request,
        CancellationToken ct = default)
    {
        var sanitizedToken = SanitizeInput(request.Token);
        var sanitizedPassword = SanitizeInput(request.NewPassword);

        var (isValidPassword, errorCode, errorMessage) = PasswordPolicy.ValidateStrongPassword(sanitizedPassword);
        if (!isValidPassword)
        {
            return ServiceResult<MessageResponse>.BadRequest(errorCode!, errorMessage!);
        }

        if (string.IsNullOrWhiteSpace(sanitizedToken))
        {
            return ServiceResult<MessageResponse>.BadRequest(
                "INVALID_OR_EXPIRED_RESET_TOKEN",
                "O link de recuperação de senha é inválido ou expirou.");
        }

        var tokenHash = HashToken(sanitizedToken);
        var resetToken = await passwordResetTokenRepository.GetByTokenHashWithUserAsync(tokenHash, ct);
        var now = DateTime.UtcNow;

        if (resetToken is null
            || resetToken.UsedAtUtc is not null
            || resetToken.ExpiresAtUtc <= now
            || resetToken.User is null
            || !resetToken.User.IsActive)
        {
            return ServiceResult<MessageResponse>.BadRequest(
                "INVALID_OR_EXPIRED_RESET_TOKEN",
                "O link de recuperação de senha é inválido ou expirou.");
        }

        resetToken.UsedAtUtc = now;
        resetToken.User.PasswordHash = BCrypt.Net.BCrypt.HashPassword(sanitizedPassword);
        resetToken.User.MustChangePassword = false;
        resetToken.User.PasswordChangedAtUtc = now;

        await unitOfWork.SaveChangesAsync(ct);
        await refreshTokenRepository.RevokeAllByUserIdAsync(resetToken.UserId, now, ct);

        return ServiceResult<MessageResponse>.Ok(
            new MessageResponse("Senha redefinida com sucesso. Faça login com sua nova senha."));
    }

    public async Task<ServiceResult<AuthTokenResponse>> ChangeInitialPasswordAsync(
        ChangeInitialPasswordRequest request,
        CancellationToken ct = default)
    {
        if (tenantContext.UserId is not Guid userId || tenantContext.AcademyId is not Guid academyId)
        {
            return ServiceResult<AuthTokenResponse>.UnauthorizedEmpty();
        }

        var user = await userRepository.GetByIdAndAcademyAsync(userId, academyId, ct);
        if (user is null || !user.IsActive)
        {
            return ServiceResult<AuthTokenResponse>.UnauthorizedEmpty();
        }

        var sanitizedCurrent = SanitizeInput(request.CurrentPassword);
        var sanitizedNew = SanitizeInput(request.NewPassword);

        if (string.IsNullOrEmpty(sanitizedCurrent)
            || !BCrypt.Net.BCrypt.Verify(sanitizedCurrent, user.PasswordHash))
        {
            return ServiceResult<AuthTokenResponse>.BadRequest(
                "INVALID_CURRENT_PASSWORD",
                "A senha atual informada está incorreta.");
        }

        var (isValidPassword, errorCode, errorMessage) = PasswordPolicy.ValidateStrongPassword(sanitizedNew);
        if (!isValidPassword)
        {
            return ServiceResult<AuthTokenResponse>.BadRequest(errorCode!, errorMessage!);
        }

        if (string.Equals(sanitizedCurrent, sanitizedNew, StringComparison.Ordinal)
            || BCrypt.Net.BCrypt.Verify(sanitizedNew, user.PasswordHash))
        {
            return ServiceResult<AuthTokenResponse>.BadRequest(
                "PASSWORD_REUSE_NOT_ALLOWED",
                "A nova senha deve ser diferente da senha temporária atual.");
        }

        var now = DateTime.UtcNow;
        user.PasswordHash = BCrypt.Net.BCrypt.HashPassword(sanitizedNew);
        user.MustChangePassword = false;
        user.PasswordChangedAtUtc = now;

        await unitOfWork.SaveChangesAsync(ct);
        await refreshTokenRepository.RevokeAllByUserIdAsync(user.Id, now, ct);

        var newTokens = await tokenService.IssueTokensAsync(user, ct);
        return ServiceResult<AuthTokenResponse>.Ok(newTokens);
    }

    private static string HashToken(string rawToken)
    {
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(rawToken));
        return Convert.ToHexString(bytes);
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
            user.AvatarUrl,
            user.MustChangePassword);
}
