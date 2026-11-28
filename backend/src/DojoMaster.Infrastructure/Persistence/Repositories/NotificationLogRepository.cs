using DojoMaster.Domain.Entities;
using DojoMaster.Domain.Enums;
using DojoMaster.Services.Abstractions.Repositories;
using Microsoft.EntityFrameworkCore;

namespace DojoMaster.Infrastructure.Persistence.Repositories;

public sealed class NotificationLogRepository(AppDbContext db) : INotificationLogRepository
{
    public Task<bool> ExistsForInvoiceAndTriggerIgnoreFiltersAsync(
        Guid invoiceId,
        NotificationTriggerType triggerType,
        CancellationToken ct = default) =>
        db.NotificationLogs
            .IgnoreQueryFilters()
            .AnyAsync(l => l.InvoiceId == invoiceId && l.TriggerType == triggerType, ct);

    public Task<NotificationLog?> GetByExternalMessageIdIgnoreFiltersAsync(
        string externalMessageId,
        CancellationToken ct = default) =>
        db.NotificationLogs
            .IgnoreQueryFilters()
            .FirstOrDefaultAsync(l => l.ExternalMessageId == externalMessageId, ct);

    public Task<List<NotificationLog>> ListByAcademyAsync(
        Guid? invoiceId,
        NotificationStatus? status,
        CancellationToken ct = default)
    {
        IQueryable<NotificationLog> query = db.NotificationLogs.AsNoTracking();

        if (invoiceId.HasValue)
        {
            var filterInvoiceId = invoiceId.Value;
            query = query.Where(l => l.InvoiceId == filterInvoiceId);
        }

        if (status.HasValue)
        {
            var filterStatus = status.Value;
            query = query.Where(l => l.Status == filterStatus);
        }

        return query
            .OrderByDescending(l => l.SentAtUtc)
            .ToListAsync(ct);
    }

    public Task AddAsync(NotificationLog log, CancellationToken ct = default)
    {
        db.NotificationLogs.Add(log);
        return Task.CompletedTask;
    }

    public Task<int> RedactRecipientPhoneByStudentIdIgnoreFiltersAsync(
        Guid studentId,
        CancellationToken ct = default) =>
        db.NotificationLogs
            .IgnoreQueryFilters()
            .Where(l => db.Invoices
                .IgnoreQueryFilters()
                .Any(i => i.Id == l.InvoiceId && i.StudentId == studentId))
            .ExecuteUpdateAsync(
                setters => setters.SetProperty(l => l.RecipientPhone, "[ANONIMIZADO]"),
                ct);
}
