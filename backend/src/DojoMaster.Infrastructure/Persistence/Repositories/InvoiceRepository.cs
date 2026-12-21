using DojoMaster.Domain.Entities;
using DojoMaster.Domain.Enums;
using DojoMaster.Services.Abstractions.Repositories;
using Microsoft.EntityFrameworkCore;

namespace DojoMaster.Infrastructure.Persistence.Repositories;

public sealed class InvoiceRepository(AppDbContext db) : IInvoiceRepository
{
    public Task<List<Invoice>> ListFilteredNoTrackingAsync(
        Guid? studentId,
        InvoiceStatus? status,
        int? month = null,
        int? year = null,
        string? search = null,
        CancellationToken ct = default)
    {
        IQueryable<Invoice> query = db.Invoices
            .AsNoTracking()
            .Include(i => i.Student);

        if (studentId.HasValue)
        {
            var filterStudentId = studentId.Value;
            query = query.Where(i => i.StudentId == filterStudentId);
        }

        if (status.HasValue)
        {
            var filterStatus = status.Value;
            query = query.Where(i => i.Status == filterStatus);
        }

        if (year.HasValue && month.HasValue)
        {
            var firstDay = new DateOnly(year.Value, month.Value, 1);
            var lastDay = firstDay.AddMonths(1).AddDays(-1);
            query = query.Where(i => i.DueDate >= firstDay && i.DueDate <= lastDay);
        }
        else if (year.HasValue)
        {
            var firstDay = new DateOnly(year.Value, 1, 1);
            var lastDay = new DateOnly(year.Value, 12, 31);
            query = query.Where(i => i.DueDate >= firstDay && i.DueDate <= lastDay);
        }

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim().ToLowerInvariant();
            query = query.Where(i =>
                (i.Description != null && i.Description.ToLower().Contains(term))
                || (i.Student != null && i.Student.FullName.ToLower().Contains(term)));
        }

        return query
            .OrderBy(i => i.DueDate)
            .ThenByDescending(i => i.CreatedAtUtc)
            .ToListAsync(ct);
    }

    public Task<List<Invoice>> ListOpenBySubscriptionIdAsync(Guid subscriptionId, CancellationToken ct = default) =>
        db.Invoices
            .Where(i => i.SubscriptionId == subscriptionId
                && (i.Status == InvoiceStatus.Pending || i.Status == InvoiceStatus.Overdue))
            .ToListAsync(ct);

    public Task<Invoice?> GetByIdAsync(Guid id, CancellationToken ct = default) =>
        db.Invoices.FirstOrDefaultAsync(i => i.Id == id, ct);

    public Task<Invoice?> GetByIdWithStudentAndGuardianAsync(Guid id, CancellationToken ct = default) =>
        db.Invoices
            .Include(i => i.Student)
                .ThenInclude(s => s!.GuardianUser)
            .Include(i => i.Student)
                .ThenInclude(s => s!.User)
            .FirstOrDefaultAsync(i => i.Id == id, ct);

    public Task<List<Invoice>> ListOpenEligibleForNotificationIgnoreFiltersAsync(
        Guid academyId,
        DateOnly targetDueDate,
        CancellationToken ct = default) =>
        db.Invoices
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Include(i => i.Student)
                .ThenInclude(s => s!.GuardianUser)
            .Include(i => i.Student)
                .ThenInclude(s => s!.User)
            .Where(i =>
                i.AcademyId == academyId
                && i.DueDate == targetDueDate
                && (i.Status == InvoiceStatus.Pending || i.Status == InvoiceStatus.Overdue)
                && i.Student != null
                && !i.Student.IsExempt
                && i.Student.Status != StudentStatus.Anonymized)
            .ToListAsync(ct);

    public Task<List<Invoice>> ListPendingByStudentIdAsync(
        Guid studentId,
        CancellationToken ct = default) =>
        db.Invoices
            .Where(i => i.StudentId == studentId && i.Status == InvoiceStatus.Pending)
            .ToListAsync(ct);

    public Task<List<Invoice>> ListOpenByStudentIdAsync(
        Guid studentId,
        CancellationToken ct = default) =>
        db.Invoices
            .Where(i => i.StudentId == studentId
                && (i.Status == InvoiceStatus.Pending || i.Status == InvoiceStatus.Overdue))
            .ToListAsync(ct);

    public Task<List<Invoice>> ListPendingByStudentIdIgnoreFiltersAsync(
        Guid studentId,
        CancellationToken ct = default) =>
        db.Invoices
            .IgnoreQueryFilters()
            .Where(i => i.StudentId == studentId && i.Status == InvoiceStatus.Pending)
            .ToListAsync(ct);

    public Task<List<Invoice>> ListByStudentIdsNoTrackingAsync(
        IReadOnlyCollection<Guid> studentIds,
        CancellationToken ct = default)
    {
        if (studentIds.Count == 0)
        {
            return Task.FromResult(new List<Invoice>());
        }

        return db.Invoices
            .AsNoTracking()
            .Where(i => studentIds.Contains(i.StudentId))
            .OrderByDescending(i => i.DueDate)
            .ThenByDescending(i => i.CreatedAtUtc)
            .ToListAsync(ct);
    }

    public Task<Invoice?> GetByExternalChargeIdIgnoreFiltersAsync(
        string externalChargeId,
        CancellationToken ct = default) =>
        db.Invoices
            .IgnoreQueryFilters()
            .FirstOrDefaultAsync(i => i.ExternalChargeId == externalChargeId, ct);

    public Task<bool> ExistsForSubscriptionInMonthIgnoreFiltersAsync(
        Guid subscriptionId,
        int year,
        int month,
        CancellationToken ct = default)
    {
        var firstDay = new DateOnly(year, month, 1);
        var lastDay = firstDay.AddMonths(1).AddDays(-1);
        return db.Invoices
            .IgnoreQueryFilters()
            .AnyAsync(
                i => i.SubscriptionId == subscriptionId
                    && i.DueDate >= firstDay
                    && i.DueDate <= lastDay,
                ct);
    }

    public Task<List<Invoice>> ListByDueDateRangeNoTrackingAsync(
        DateOnly fromInclusive,
        DateOnly toInclusive,
        CancellationToken ct = default) =>
        db.Invoices
            .AsNoTracking()
            .Where(i => i.DueDate >= fromInclusive && i.DueDate <= toInclusive)
            .ToListAsync(ct);

    public Task<List<Invoice>> ListWithStudentByStatusNoTrackingAsync(
        InvoiceStatus status,
        CancellationToken ct = default) =>
        db.Invoices
            .AsNoTracking()
            .Include(i => i.Student)
            .Where(i => i.Status == status)
            .OrderBy(i => i.DueDate)
            .ThenBy(i => i.Id)
            .ToListAsync(ct);

    public Task<List<Invoice>> ListPendingWithStudentByDueDateRangeNoTrackingAsync(
        DateOnly fromInclusive,
        DateOnly toInclusive,
        CancellationToken ct = default) =>
        db.Invoices
            .AsNoTracking()
            .Include(i => i.Student)
            .Where(i =>
                i.Status == InvoiceStatus.Pending
                && i.DueDate >= fromInclusive
                && i.DueDate <= toInclusive)
            .OrderBy(i => i.DueDate)
            .ThenBy(i => i.Id)
            .ToListAsync(ct);

    public void Add(Invoice invoice) => db.Invoices.Add(invoice);
}
