using DojoMaster.Domain.Entities;

namespace DojoMaster.Services.Abstractions.Repositories;

public interface IRefreshTokenRepository
{
    Task<RefreshToken?> GetByTokenHashWithUserNoTrackingAsync(string tokenHash, CancellationToken ct = default);
    Task<int> RevokeIfActiveAsync(Guid refreshTokenId, DateTime revokedAtUtc, CancellationToken ct = default);
    Task<int> RevokeAllByUserIdAsync(Guid userId, DateTime revokedAtUtc, CancellationToken ct = default);
    Task<List<RefreshToken>> GetActiveByUserIdAsync(Guid userId, CancellationToken ct = default);
    void Add(RefreshToken refreshToken);
}
