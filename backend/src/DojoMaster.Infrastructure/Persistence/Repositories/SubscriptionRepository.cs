using DojoMaster.Domain.Entities;
using DojoMaster.Domain.Enums;
using DojoMaster.Services.Abstractions.Repositories;
using Microsoft.EntityFrameworkCore;

namespace DojoMaster.Infrastructure.Persistence.Repositories;

public sealed class SubscriptionRepository(AppDbContext db) : ISubscriptionRepository
{
    public Task<List<Subscription>> ListWithDetailsNoTrackingAsync(
        Guid? studentId,
        CancellationToken ct = default)
    {
        IQueryable<Subscription> query = db.Subscriptions
            .AsNoTracking()
            .Include(s => s.Invoices);

        if (studentId.HasValue)
        {
            var filterStudentId = studentId.Value;
            query = query.Where(s => s.StudentId == filterStudentId);
        }

        return query
            .OrderByDescending(s => s.CreatedAtUtc)
            .ToListAsync(ct);
    }

    public Task<Subscription?> GetByIdAsync(Guid id, CancellationToken ct = default) =>
        db.Subscriptions.FirstOrDefaultAsync(s => s.Id == id, ct);

    public Task<List<Subscription>> ListActiveByStudentIdAsync(
        Guid studentId,
        CancellationToken ct = default) =>
        db.Subscriptions
            .Where(s => s.StudentId == studentId && s.Status == SubscriptionStatus.Active)
            .ToListAsync(ct);

    public Task<List<Subscription>> ListActiveOrPausedByStudentIdAsync(
        Guid studentId,
        CancellationToken ct = default) =>
        db.Subscriptions
            .Where(s =>
                s.StudentId == studentId
                && (s.Status == SubscriptionStatus.Active || s.Status == SubscriptionStatus.Paused))
            .ToListAsync(ct);

    public Task<List<Subscription>> ListActiveOrPausedByStudentIdIgnoreFiltersAsync(
        Guid studentId,
        CancellationToken ct = default) =>
        db.Subscriptions
            .IgnoreQueryFilters()
            .Where(s =>
                s.StudentId == studentId
                && (s.Status == SubscriptionStatus.Active || s.Status == SubscriptionStatus.Paused))
            .ToListAsync(ct);

    public Task<Subscription?> GetByExternalSubscriptionIdIgnoreFiltersAsync(
        string externalSubscriptionId,
        CancellationToken ct = default) =>
        db.Subscriptions
            .IgnoreQueryFilters()
            .Include(s => s.Student)
            .FirstOrDefaultAsync(s => s.ExternalSubscriptionId == externalSubscriptionId, ct);

    public Task<List<Subscription>> ListActiveForRecurringBillingIgnoreFiltersAsync(
        CancellationToken ct = default) =>
        db.Subscriptions
            .IgnoreQueryFilters()
            .Include(s => s.Student)
            .Include(s => s.Plan)
            .Where(s =>
                s.Status == SubscriptionStatus.Active
                && s.PaymentMethod != PaymentMethodPreference.CreditCardRecurring
                && s.Student != null
                && s.Student.Status == StudentStatus.Active
                && !s.Student.IsExempt)
            .ToListAsync(ct);

    public void Add(Subscription subscription) => db.Subscriptions.Add(subscription);
}
