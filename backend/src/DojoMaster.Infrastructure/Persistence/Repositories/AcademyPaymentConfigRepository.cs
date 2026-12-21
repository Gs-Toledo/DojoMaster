using DojoMaster.Domain.Entities;
using DojoMaster.Services.Abstractions.Repositories;
using Microsoft.EntityFrameworkCore;

namespace DojoMaster.Infrastructure.Persistence.Repositories;

public sealed class AcademyPaymentConfigRepository(AppDbContext db) : IAcademyPaymentConfigRepository
{
    public Task<AcademyPaymentConfig?> GetByAcademyIdAsync(Guid academyId, CancellationToken ct = default) =>
        db.AcademyPaymentConfigs
            .FirstOrDefaultAsync(c => c.AcademyId == academyId, ct);

    public Task<AcademyPaymentConfig?> GetByAcademyIdIgnoreFiltersNoTrackingAsync(Guid academyId, CancellationToken ct = default) =>
        db.AcademyPaymentConfigs
            .IgnoreQueryFilters()
            .AsNoTracking()
            .FirstOrDefaultAsync(c => c.AcademyId == academyId, ct);

    public Task<AcademyPaymentConfig?> GetByAcademySlugIgnoreFiltersNoTrackingAsync(
        string normalizedSlug,
        CancellationToken ct = default) =>
        db.AcademyPaymentConfigs
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Include(c => c.Academy)
            .FirstOrDefaultAsync(c => c.Academy != null && c.Academy.Slug == normalizedSlug, ct);

    public Task<List<PaymentConfigAuditLog>> ListRecentAuditLogsAsync(
        Guid academyId,
        int take = 20,
        CancellationToken ct = default) =>
        db.PaymentConfigAuditLogs
            .AsNoTracking()
            .Where(l => l.AcademyId == academyId)
            .OrderByDescending(l => l.CreatedAtUtc)
            .Take(Math.Clamp(take, 1, 100))
            .ToListAsync(ct);

    public void Add(AcademyPaymentConfig config) => db.AcademyPaymentConfigs.Add(config);

    public void AddAuditLog(PaymentConfigAuditLog log) => db.PaymentConfigAuditLogs.Add(log);
}
