using DojoMaster.Domain.Entities;

namespace DojoMaster.Services.Abstractions.Repositories;

public interface ISubscriptionRepository
{
    Task<List<Subscription>> ListWithDetailsNoTrackingAsync(Guid? studentId, CancellationToken ct = default);
    Task<Subscription?> GetByIdAsync(Guid id, CancellationToken ct = default);
    Task<List<Subscription>> ListActiveByStudentIdAsync(Guid studentId, CancellationToken ct = default);
    Task<List<Subscription>> ListActiveOrPausedByStudentIdAsync(Guid studentId, CancellationToken ct = default);
    Task<List<Subscription>> ListActiveOrPausedByStudentIdIgnoreFiltersAsync(Guid studentId, CancellationToken ct = default);
    Task<Subscription?> GetByExternalSubscriptionIdIgnoreFiltersAsync(string externalSubscriptionId, CancellationToken ct = default);
    Task<List<Subscription>> ListActiveForRecurringBillingIgnoreFiltersAsync(CancellationToken ct = default);
    void Add(Subscription subscription);
}
