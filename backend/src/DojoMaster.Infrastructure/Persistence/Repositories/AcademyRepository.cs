using DojoMaster.Domain.Entities;
using DojoMaster.Services.Abstractions.Repositories;
using Microsoft.EntityFrameworkCore;

namespace DojoMaster.Infrastructure.Persistence.Repositories;

public sealed class AcademyRepository(AppDbContext db) : IAcademyRepository
{
    public Task<List<Academy>> ListAllIgnoreFiltersNoTrackingAsync(CancellationToken ct = default) =>
        db.Academies
            .IgnoreQueryFilters()
            .AsNoTracking()
            .OrderBy(a => a.Name)
            .ToListAsync(ct);

    public Task<Academy?> GetBySlugIgnoreFiltersNoTrackingAsync(string normalizedSlug, CancellationToken ct = default) =>
        db.Academies
            .IgnoreQueryFilters()
            .AsNoTracking()
            .FirstOrDefaultAsync(a => a.Slug == normalizedSlug, ct);

    public Task<Academy?> GetByIdAsync(Guid id, CancellationToken ct = default) =>
        db.Academies
            .FirstOrDefaultAsync(a => a.Id == id, ct);

    public Task<Academy?> GetByIdNoTrackingAsync(Guid id, CancellationToken ct = default) =>
        db.Academies
            .AsNoTracking()
            .FirstOrDefaultAsync(a => a.Id == id, ct);

    public Task<int> GetDefaultRetentionDaysNoTrackingAsync(Guid academyId, CancellationToken ct = default) =>
        db.Academies
            .AsNoTracking()
            .Where(a => a.Id == academyId)
            .Select(a => a.DefaultRetentionDays)
            .FirstOrDefaultAsync(ct);

    public void Add(Academy academy) => db.Academies.Add(academy);
}
