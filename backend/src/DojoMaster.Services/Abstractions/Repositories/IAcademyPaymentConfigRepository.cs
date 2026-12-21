using DojoMaster.Domain.Entities;

namespace DojoMaster.Services.Abstractions.Repositories;

public interface IAcademyPaymentConfigRepository
{
    Task<AcademyPaymentConfig?> GetByAcademyIdAsync(Guid academyId, CancellationToken ct = default);
    Task<AcademyPaymentConfig?> GetByAcademyIdIgnoreFiltersNoTrackingAsync(Guid academyId, CancellationToken ct = default);
    Task<AcademyPaymentConfig?> GetByAcademySlugIgnoreFiltersNoTrackingAsync(string normalizedSlug, CancellationToken ct = default);
    Task<List<PaymentConfigAuditLog>> ListRecentAuditLogsAsync(Guid academyId, int take = 20, CancellationToken ct = default);
    void Add(AcademyPaymentConfig config);
    void AddAuditLog(PaymentConfigAuditLog log);
}
