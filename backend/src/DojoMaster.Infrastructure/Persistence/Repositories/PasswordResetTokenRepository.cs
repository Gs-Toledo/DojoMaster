using DojoMaster.Domain.Entities;
using DojoMaster.Services.Abstractions.Repositories;
using Microsoft.EntityFrameworkCore;

namespace DojoMaster.Infrastructure.Persistence.Repositories;

public sealed class PasswordResetTokenRepository(AppDbContext db) : IPasswordResetTokenRepository
{
    public Task<PasswordResetToken?> GetByTokenHashWithUserAsync(
        string tokenHash,
        CancellationToken ct = default) =>
        db.PasswordResetTokens
            .IgnoreQueryFilters()
            .Include(t => t.User)
            .FirstOrDefaultAsync(t => t.TokenHash == tokenHash, ct);

    public Task<int> InvalidateActiveByUserIdAsync(
        Guid userId,
        DateTime invalidatedAtUtc,
        CancellationToken ct = default) =>
        db.PasswordResetTokens
            .IgnoreQueryFilters()
            .Where(t => t.UserId == userId && t.UsedAtUtc == null)
            .ExecuteUpdateAsync(
                setters => setters.SetProperty(t => t.UsedAtUtc, invalidatedAtUtc),
                ct);

    public void Add(PasswordResetToken token) => db.PasswordResetTokens.Add(token);
}
