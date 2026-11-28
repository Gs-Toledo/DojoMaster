using DojoMaster.Domain.Entities;
using DojoMaster.Services.Abstractions.Repositories;
using Microsoft.EntityFrameworkCore;

namespace DojoMaster.Infrastructure.Persistence.Repositories;

public sealed class PlanRepository(AppDbContext db) : IPlanRepository
{
    public Task<List<Plan>> ListOrderedNoTrackingAsync(CancellationToken ct = default) =>
        db.Plans
            .AsNoTracking()
            .OrderBy(p => p.Name)
            .ToListAsync(ct);

    public Task<Plan?> GetByIdAsync(Guid id, CancellationToken ct = default) =>
        db.Plans.FirstOrDefaultAsync(p => p.Id == id, ct);

    public Task<Plan?> GetByIdNoTrackingAsync(Guid id, CancellationToken ct = default) =>
        db.Plans
            .AsNoTracking()
            .FirstOrDefaultAsync(p => p.Id == id, ct);

    public void Add(Plan plan) => db.Plans.Add(plan);
}
