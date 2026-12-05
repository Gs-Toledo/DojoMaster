using DojoMaster.Domain.Entities;

namespace DojoMaster.Services.Abstractions.Repositories;

public interface IPasswordResetTokenRepository
{
    Task<PasswordResetToken?> GetByTokenHashWithUserAsync(string tokenHash, CancellationToken ct = default);
    Task<int> InvalidateActiveByUserIdAsync(Guid userId, DateTime invalidatedAtUtc, CancellationToken ct = default);
    void Add(PasswordResetToken token);
}
