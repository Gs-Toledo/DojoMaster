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
        CancellationToken ct = default)
    {
        IQueryable<Invoice> query = db.Invoices.AsNoTracking();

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

        return query
            .OrderBy(i => i.DueDate)
            .ThenByDescending(i => i.CreatedAtUtc)
            .ToListAsync(ct);
    }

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
                && i.Student.Status != StudentStatus.Anonymized)
            .ToListAsync(ct);

    public Task<List<Invoice>> ListPendingByStudentIdAsync(
        Guid studentId,
        CancellationToken ct = default) =>
        db.Invoices
            .Where(i => i.StudentId == studentId && i.Status == InvoiceStatus.Pending)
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
