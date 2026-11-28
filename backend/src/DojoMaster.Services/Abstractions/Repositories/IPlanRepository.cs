using DojoMaster.Domain.Entities;

namespace DojoMaster.Services.Abstractions.Repositories;

public interface IPlanRepository
{
    Task<List<Plan>> ListOrderedNoTrackingAsync(CancellationToken ct = default);
    Task<Plan?> GetByIdAsync(Guid id, CancellationToken ct = default);
    Task<Plan?> GetByIdNoTrackingAsync(Guid id, CancellationToken ct = default);
    void Add(Plan plan);
}
