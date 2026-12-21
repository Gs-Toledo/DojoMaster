using DojoMaster.Domain.Entities;
using DojoMaster.Services.Abstractions.Repositories;
using Microsoft.EntityFrameworkCore;

namespace DojoMaster.Infrastructure.Persistence.Repositories;

public sealed class RefreshTokenRepository(AppDbContext db) : IRefreshTokenRepository
{
    public Task<RefreshToken?> GetByTokenHashWithUserNoTrackingAsync(
        string tokenHash,
        CancellationToken ct = default) =>
        db.RefreshTokens
            .AsNoTracking()
            .Include(rt => rt.User)
            .FirstOrDefaultAsync(rt => rt.TokenHash == tokenHash, ct);

    public Task<int> RevokeIfActiveAsync(
        Guid refreshTokenId,
        DateTime revokedAtUtc,
        CancellationToken ct = default) =>
        db.RefreshTokens
            .Where(rt => rt.Id == refreshTokenId && rt.RevokedAtUtc == null)
            .ExecuteUpdateAsync(
                setters => setters.SetProperty(rt => rt.RevokedAtUtc, revokedAtUtc),
                ct);

    public Task<int> RevokeAllByUserIdAsync(
        Guid userId,
        DateTime revokedAtUtc,
        CancellationToken ct = default) =>
        db.RefreshTokens
            .Where(rt => rt.UserId == userId && rt.RevokedAtUtc == null)
            .ExecuteUpdateAsync(
                setters => setters.SetProperty(rt => rt.RevokedAtUtc, revokedAtUtc),
                ct);

    public Task<List<RefreshToken>> GetActiveByUserIdAsync(
        Guid userId,
        CancellationToken ct = default) =>
        db.RefreshTokens
            .Where(rt => rt.UserId == userId && rt.RevokedAtUtc == null)
            .ToListAsync(ct);

    public void Add(RefreshToken refreshToken) => db.RefreshTokens.Add(refreshToken);
}
