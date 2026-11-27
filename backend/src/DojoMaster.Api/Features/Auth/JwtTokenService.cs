using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using DojoMaster.Api.Data;
using DojoMaster.Api.Data.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;

namespace DojoMaster.Api.Features.Auth;

public sealed class JwtOptions
{
    public const string SectionName = "Jwt";

    public string Key { get; set; } = string.Empty;
    public string Issuer { get; set; } = "DojoMaster.Api";
    public string Audience { get; set; } = "DojoMaster.Client";
    public int AccessTokenMinutes { get; set; } = 15;
    public int RefreshTokenDays { get; set; } = 30;
}

public sealed record AuthTokenResponse(string AccessToken, string RefreshToken, DateTime ExpiresAtUtc);

public sealed record CurrentUserDto(Guid Id, Guid AcademyId, string Email, string? Cpf, string Role);

public interface IJwtTokenService
{
    Task<AuthTokenResponse> IssueTokensAsync(User user, CancellationToken ct = default);
    Task<AuthTokenResponse?> RefreshAsync(string refreshToken, CancellationToken ct = default);
}

public sealed class JwtTokenService(AppDbContext db, IOptions<JwtOptions> options) : IJwtTokenService
{
    private readonly JwtOptions _options = options.Value;

    public async Task<AuthTokenResponse> IssueTokensAsync(User user, CancellationToken ct = default)
    {
        var response = CreateTokenPair(user, out var refreshTokenEntity);
        db.RefreshTokens.Add(refreshTokenEntity);
        await db.SaveChangesAsync(ct);
        return response;
    }

    public async Task<AuthTokenResponse?> RefreshAsync(string refreshToken, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(refreshToken))
        {
            return null;
        }

        var tokenHash = HashToken(refreshToken.Trim());
        var existing = await db.RefreshTokens
            .AsNoTracking()
            .Include(rt => rt.User)
            .FirstOrDefaultAsync(rt => rt.TokenHash == tokenHash, ct);

        var now = DateTime.UtcNow;
        if (existing is null
            || existing.RevokedAtUtc is not null
            || existing.ExpiresAtUtc <= now
            || existing.User is null
            || !existing.User.IsActive)
        {
            return null;
        }

        var updatedRows = await db.RefreshTokens
            .Where(rt => rt.Id == existing.Id && rt.RevokedAtUtc == null)
            .ExecuteUpdateAsync(
                setters => setters.SetProperty(rt => rt.RevokedAtUtc, now),
                ct);

        if (updatedRows != 1)
        {
            return null;
        }

        var response = CreateTokenPair(existing.User, out var replacementEntity);
        db.RefreshTokens.Add(replacementEntity);
        await db.SaveChangesAsync(ct);

        return response;
    }

    private AuthTokenResponse CreateTokenPair(User user, out RefreshToken refreshTokenEntity)
    {
        var now = DateTime.UtcNow;
        var accessExpiresAtUtc = now.AddMinutes(_options.AccessTokenMinutes);

        var claims = new[]
        {
            new Claim("sub", user.Id.ToString()),
            new Claim("academy_id", user.AcademyId.ToString()),
            new Claim("role", user.Role.ToString()),
            new Claim("email", user.Email)
        };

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
