using DojoMaster.Domain.Entities;

namespace DojoMaster.Services.Abstractions.Repositories;

public interface IAcademyRepository
{
    Task<List<Academy>> ListAllIgnoreFiltersNoTrackingAsync(CancellationToken ct = default);
    Task<Academy?> GetBySlugIgnoreFiltersNoTrackingAsync(string normalizedSlug, CancellationToken ct = default);
    Task<Academy?> GetByIdAsync(Guid id, CancellationToken ct = default);
    Task<Academy?> GetByIdNoTrackingAsync(Guid id, CancellationToken ct = default);
    Task<int> GetDefaultRetentionDaysNoTrackingAsync(Guid academyId, CancellationToken ct = default);
    void Add(Academy academy);
}
