using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using DojoMaster.Domain.Entities;
using DojoMaster.Services.Abstractions;
using DojoMaster.Services.Abstractions.Repositories;
using DojoMaster.Services.DTOs;
using Microsoft.Extensions.Configuration;
using Microsoft.IdentityModel.Tokens;

namespace DojoMaster.Services.Services;

public sealed class JwtOptions
{
    public const string SectionName = "Jwt";

    public string Key { get; set; } = string.Empty;
    public string Issuer { get; set; } = "DojoMaster.Api";
    public string Audience { get; set; } = "DojoMaster.Client";
    public int AccessTokenMinutes { get; set; } = 15;
    public int RefreshTokenDays { get; set; } = 30;

    public static JwtOptions FromConfiguration(IConfiguration configuration)
    {
        var section = configuration.GetSection(SectionName);

        return new JwtOptions
        {
            Key = section["Key"] ?? string.Empty,
            Issuer = string.IsNullOrWhiteSpace(section["Issuer"]) ? "DojoMaster.Api" : section["Issuer"]!,
            Audience = string.IsNullOrWhiteSpace(section["Audience"]) ? "DojoMaster.Client" : section["Audience"]!,
            AccessTokenMinutes = int.TryParse(section["AccessTokenMinutes"], out var accessMinutes) && accessMinutes > 0
                ? accessMinutes
                : 15,
            RefreshTokenDays = int.TryParse(section["RefreshTokenDays"], out var refreshDays) && refreshDays > 0
                ? refreshDays
                : 30
        };
    }
}

public interface IJwtTokenService
{
    Task<AuthTokenResponse> IssueTokensAsync(User user, CancellationToken ct = default);
    Task<AuthTokenResponse?> RefreshAsync(string refreshToken, CancellationToken ct = default);
}

public sealed class JwtTokenService(
    IRefreshTokenRepository refreshTokenRepository,
    IUnitOfWork unitOfWork,
    IConfiguration configuration) : IJwtTokenService
{
    private readonly JwtOptions _options = JwtOptions.FromConfiguration(configuration);

    public async Task<AuthTokenResponse> IssueTokensAsync(User user, CancellationToken ct = default)
    {
        var response = CreateTokenPair(user, out var refreshTokenEntity);
        refreshTokenRepository.Add(refreshTokenEntity);
        await unitOfWork.SaveChangesAsync(ct);
        return response;
    }

    public async Task<AuthTokenResponse?> RefreshAsync(string refreshToken, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(refreshToken))
        {
            return null;
        }

        var tokenHash = HashToken(refreshToken.Trim());
        var existing = await refreshTokenRepository.GetByTokenHashWithUserNoTrackingAsync(tokenHash, ct);

        var now = DateTime.UtcNow;
        if (existing is null
            || existing.RevokedAtUtc is not null
            || existing.ExpiresAtUtc <= now
            || existing.User is null
            || !existing.User.IsActive)
        {
            return null;
        }

        var updatedRows = await refreshTokenRepository.RevokeIfActiveAsync(existing.Id, now, ct);
        if (updatedRows != 1)
        {
            return null;
        }

        var response = CreateTokenPair(existing.User, out var replacementEntity);
        refreshTokenRepository.Add(replacementEntity);
        await unitOfWork.SaveChangesAsync(ct);

        return response;
    }

    private AuthTokenResponse CreateTokenPair(User user, out RefreshToken refreshTokenEntity)
    {
        var now = DateTime.UtcNow;
        var accessExpiresAtUtc = now.AddMinutes(_options.AccessTokenMinutes);

        var claims = new List<Claim>
        {
            new("sub", user.Id.ToString()),
            new("role", user.Role.ToString()),
            new("email", user.Email),
            new("scope", user.Role == Domain.Enums.UserRole.SuperAdmin ? "platform" : "academy"),
            new("must_change_password", user.MustChangePassword ? "true" : "false")
        };

        if (user.AcademyId.HasValue)
        {
            claims.Add(new Claim("academy_id", user.AcademyId.Value.ToString()));
        }

        var signingKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(_options.Key));
        var credentials = new SigningCredentials(signingKey, SecurityAlgorithms.HmacSha256);

        var jwt = new JwtSecurityToken(
            issuer: _options.Issuer,
            audience: _options.Audience,
            claims: claims,
            notBefore: now,
            expires: accessExpiresAtUtc,
            signingCredentials: credentials);

        var accessToken = new JwtSecurityTokenHandler().WriteToken(jwt);
        var rawRefreshToken = Convert.ToBase64String(RandomNumberGenerator.GetBytes(64));

        refreshTokenEntity = new RefreshToken
        {
            Id = Guid.NewGuid(),
            UserId = user.Id,
            TokenHash = HashToken(rawRefreshToken),
            ExpiresAtUtc = now.AddDays(_options.RefreshTokenDays),
            CreatedAtUtc = now
        };

        return new AuthTokenResponse(accessToken, rawRefreshToken, accessExpiresAtUtc);
    }

    private static string HashToken(string rawToken)
    {
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(rawToken));
        return Convert.ToHexString(bytes);
    }
}
