using DojoMaster.Domain.Entities;
using DojoMaster.Domain.Enums;

namespace DojoMaster.Services.Abstractions.Repositories;

public interface INotificationLogRepository
{
    Task<bool> ExistsForInvoiceAndTriggerIgnoreFiltersAsync(
        Guid invoiceId,
        NotificationTriggerType triggerType,
        CancellationToken ct = default);

    Task<NotificationLog?> GetByExternalMessageIdIgnoreFiltersAsync(
        string externalMessageId,
        CancellationToken ct = default);

    Task<List<NotificationLog>> ListByAcademyAsync(
        Guid? invoiceId,
        NotificationStatus? status,
        CancellationToken ct = default);

    Task AddAsync(NotificationLog log, CancellationToken ct = default);

    Task<int> RedactRecipientPhoneByStudentIdIgnoreFiltersAsync(
        Guid studentId,
        CancellationToken ct = default);
}
