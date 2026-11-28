using DojoMaster.Domain.Entities;
using DojoMaster.Services.Abstractions.Repositories;
using Microsoft.EntityFrameworkCore;

namespace DojoMaster.Infrastructure.Persistence.Repositories;

public sealed class ModalityRepository(AppDbContext db) : IModalityRepository
{
    public Task<bool> AnyAsync(CancellationToken ct = default) =>
        db.Modalities.AnyAsync(ct);

    public Task<bool> AnyByAcademyIgnoreFiltersAsync(Guid academyId, CancellationToken ct = default) =>
        db.Modalities
            .IgnoreQueryFilters()
            .AnyAsync(m => m.AcademyId == academyId, ct);

    public Task<List<Modality>> ListActiveOrderedNoTrackingAsync(CancellationToken ct = default) =>
        db.Modalities
            .AsNoTracking()
            .Where(m => m.IsActive)
            .OrderBy(m => m.Name)
            .ToListAsync(ct);

    public Task<List<Modality>> ListActiveByAcademyOrderedIgnoreFiltersNoTrackingAsync(
        Guid academyId,
        CancellationToken ct = default) =>
        db.Modalities
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Where(m => m.AcademyId == academyId && m.IsActive)
            .OrderBy(m => m.Name)
            .ToListAsync(ct);

    public Task<bool> ExistsByNameLowerAsync(string normalizedNameLower, CancellationToken ct = default) =>
        db.Modalities
            .AnyAsync(m => m.Name.ToLower() == normalizedNameLower, ct);

    public Task<List<Modality>> GetByIdsAsync(IReadOnlyCollection<Guid> ids, CancellationToken ct = default) =>
        db.Modalities
            .Where(m => ids.Contains(m.Id))
            .ToListAsync(ct);

    public Task<int> CountByAcademyAndIdsIgnoreFiltersAsync(
        Guid academyId,
        IReadOnlyCollection<Guid> ids,
        CancellationToken ct = default) =>
        db.Modalities
            .IgnoreQueryFilters()
            .CountAsync(m => m.AcademyId == academyId && ids.Contains(m.Id), ct);

    public void Add(Modality modality) => db.Modalities.Add(modality);

    public void AddRange(IEnumerable<Modality> modalities) => db.Modalities.AddRange(modalities);
}
