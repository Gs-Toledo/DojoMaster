using DojoMaster.Domain.Entities;
using DojoMaster.Domain.Enums;

namespace DojoMaster.Services.Abstractions.Repositories;

public interface IInvoiceRepository
{
    Task<List<Invoice>> ListFilteredNoTrackingAsync(
        Guid? studentId,
        InvoiceStatus? status,
        int? month = null,
        int? year = null,
        string? search = null,
        CancellationToken ct = default);

    Task<Invoice?> GetByIdAsync(Guid id, CancellationToken ct = default);
    Task<Invoice?> GetByIdWithStudentAndGuardianAsync(Guid id, CancellationToken ct = default);
    Task<List<Invoice>> ListPendingByStudentIdAsync(Guid studentId, CancellationToken ct = default);
    Task<List<Invoice>> ListOpenByStudentIdAsync(Guid studentId, CancellationToken ct = default);
    Task<List<Invoice>> ListOpenBySubscriptionIdAsync(Guid subscriptionId, CancellationToken ct = default);
    Task<List<Invoice>> ListPendingByStudentIdIgnoreFiltersAsync(Guid studentId, CancellationToken ct = default);
    Task<List<Invoice>> ListByStudentIdsNoTrackingAsync(IReadOnlyCollection<Guid> studentIds, CancellationToken ct = default);
    Task<List<Invoice>> ListOpenEligibleForNotificationIgnoreFiltersAsync(Guid academyId, DateOnly targetDueDate, CancellationToken ct = default);
    Task<Invoice?> GetByExternalChargeIdIgnoreFiltersAsync(string externalChargeId, CancellationToken ct = default);
    Task<bool> ExistsForSubscriptionInMonthIgnoreFiltersAsync(Guid subscriptionId, int year, int month, CancellationToken ct = default);
    Task<List<Invoice>> ListByDueDateRangeNoTrackingAsync(DateOnly fromInclusive, DateOnly toInclusive, CancellationToken ct = default);
    Task<List<Invoice>> ListWithStudentByStatusNoTrackingAsync(InvoiceStatus status, CancellationToken ct = default);
    Task<List<Invoice>> ListPendingWithStudentByDueDateRangeNoTrackingAsync(DateOnly fromInclusive, DateOnly toInclusive, CancellationToken ct = default);
    void Add(Invoice invoice);
}
