using DojoMaster.Domain.Entities;

namespace DojoMaster.Services.Abstractions.Repositories;

public interface IModalityRepository
{
    Task<bool> AnyAsync(CancellationToken ct = default);
    Task<bool> AnyByAcademyIgnoreFiltersAsync(Guid academyId, CancellationToken ct = default);
    Task<List<Modality>> ListActiveOrderedNoTrackingAsync(CancellationToken ct = default);
    Task<List<Modality>> ListActiveByAcademyOrderedIgnoreFiltersNoTrackingAsync(Guid academyId, CancellationToken ct = default);
    Task<bool> ExistsByNameLowerAsync(string normalizedNameLower, CancellationToken ct = default);
    Task<List<Modality>> GetByIdsAsync(IReadOnlyCollection<Guid> ids, CancellationToken ct = default);
    Task<int> CountByAcademyAndIdsIgnoreFiltersAsync(Guid academyId, IReadOnlyCollection<Guid> ids, CancellationToken ct = default);
    void Add(Modality modality);
    void AddRange(IEnumerable<Modality> modalities);
}
