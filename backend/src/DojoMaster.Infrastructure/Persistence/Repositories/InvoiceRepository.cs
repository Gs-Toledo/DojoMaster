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

    public Task<List<Invoice>> ListPendingByStudentIdAsync(
        Guid studentId,
        CancellationToken ct = default) =>
        db.Invoices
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

    public void Add(Invoice invoice) => db.Invoices.Add(invoice);
}
