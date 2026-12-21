using System.Globalization;
using DojoMaster.Domain.Entities;
using DojoMaster.Domain.Enums;
using DojoMaster.Services.Abstractions;
using DojoMaster.Services.Abstractions.Repositories;
using DojoMaster.Services.Common;
using DojoMaster.Services.DTOs;

namespace DojoMaster.Services.Services;

public interface IBillingNotificationService
{
    Task<ServiceResult<List<BillingNotificationRuleDto>>> GetRulesAsync(CancellationToken ct = default);

    Task<ServiceResult<List<BillingNotificationRuleDto>>> UpsertRulesAsync(
        UpsertNotificationRulesRequest request,
        CancellationToken ct = default);

    Task<ServiceResult<List<NotificationLogDto>>> ListLogsAsync(
        Guid? invoiceId,
        string? status,
        CancellationToken ct = default);

    Task<ServiceResult<NotificationLogDto>> ResendForInvoiceAsync(
        Guid invoiceId,
        CancellationToken ct = default);

    Task<int> ProcessDueNotificationsAsync(
        DateOnly today,
        CancellationToken ct = default);

    Task<ServiceResult> ProcessMetaStatusWebhookAsync(
        MetaWhatsAppWebhookPayload payload,
        CancellationToken ct = default);
}

public sealed class BillingNotificationService(
    INotificationRuleRepository ruleRepository,
    INotificationLogRepository logRepository,
    IInvoiceRepository invoiceRepository,
    IWhatsAppClient whatsAppClient,
    ITenantContext tenantContext,
    IUnitOfWork unitOfWork) : IBillingNotificationService
{
    private const string DefaultReminderTemplate = "cobranca_boleto_lembrete";
    private const string DefaultDueDateTemplate = "cobranca_boleto_vencimento";
    private const string DefaultOverdueTemplate = "cobranca_boleto_atraso";
    private static readonly CultureInfo PtBrCulture = CultureInfo.GetCultureInfo("pt-BR");

    public async Task<ServiceResult<List<BillingNotificationRuleDto>>> GetRulesAsync(
        CancellationToken ct = default)
    {
        if (tenantContext.AcademyId is null)
        {
            return ServiceResult<List<BillingNotificationRuleDto>>.UnauthorizedEmpty();
        }

        var academyId = tenantContext.AcademyId.Value;
        var rules = await ruleRepository.ListByAcademyAsync(ct);

        if (rules.Count == 0)
        {
            var defaults = new List<BillingNotificationRule>
            {
                new()
                {
                    AcademyId = academyId,
                    TriggerType = NotificationTriggerType.BeforeDue,
                    DaysOffset = -3,
                    TemplateName = DefaultReminderTemplate,
                    IsActive = true
                },
                new()
                {
                    AcademyId = academyId,
                    TriggerType = NotificationTriggerType.OnDueDate,
                    DaysOffset = 0,
                    TemplateName = DefaultDueDateTemplate,
                    IsActive = true
                },
                new()
                {
                    AcademyId = academyId,
                    TriggerType = NotificationTriggerType.AfterDue,
                    DaysOffset = 3,
                    TemplateName = DefaultOverdueTemplate,
                    IsActive = true
                }
            };

            await ruleRepository.UpsertRulesAsync(academyId, defaults, ct);
            await unitOfWork.SaveChangesAsync(ct);
            rules = await ruleRepository.ListByAcademyAsync(ct);
        }

        return ServiceResult<List<BillingNotificationRuleDto>>.Ok(
            rules.Select(ToDto).ToList());
    }

    public async Task<ServiceResult<List<BillingNotificationRuleDto>>> UpsertRulesAsync(
        UpsertNotificationRulesRequest request,
        CancellationToken ct = default)
    {
        if (tenantContext.AcademyId is null)
        {
            return ServiceResult<List<BillingNotificationRuleDto>>.UnauthorizedEmpty();
        }

        if (request?.Rules is null || request.Rules.Count == 0)
        {
            return ServiceResult<List<BillingNotificationRuleDto>>.BadRequest(
                "INVALID_REQUEST",
                "Informe ao menos uma regra de notificação.");
        }

        var academyId = tenantContext.AcademyId.Value;
        var seenTriggers = new HashSet<NotificationTriggerType>();
        var entities = new List<BillingNotificationRule>(request.Rules.Count);

        foreach (var item in request.Rules)
        {
            var rawTrigger = item?.TriggerType?.Trim();
            if (item is null
                || string.IsNullOrWhiteSpace(rawTrigger)
                || int.TryParse(rawTrigger, out _)
                || !Enum.TryParse<NotificationTriggerType>(rawTrigger, ignoreCase: true, out var triggerType)
                || !Enum.IsDefined(triggerType)
                || triggerType == NotificationTriggerType.ManualResend)
            {
                return ServiceResult<List<BillingNotificationRuleDto>>.BadRequest(
                    "INVALID_REQUEST",
                    $"Tipo de gatilho inválido: '{item?.TriggerType}'.");
            }

            if (item.DaysOffset is < -60 or > 60)
            {
                return ServiceResult<List<BillingNotificationRuleDto>>.BadRequest(
                    "INVALID_REQUEST",
                    "O deslocamento em dias deve estar entre -60 e 60.");
            }

            if (!seenTriggers.Add(triggerType))
            {
                return ServiceResult<List<BillingNotificationRuleDto>>.BadRequest(
                    "INVALID_REQUEST",
                    $"Gatilho duplicado na requisição: '{triggerType}'.");
            }

            if (string.IsNullOrWhiteSpace(item.TemplateName) || item.TemplateName.Trim().Length > 120)
            {
                return ServiceResult<List<BillingNotificationRuleDto>>.BadRequest(
                    "INVALID_REQUEST",
                    "Nome do template WhatsApp é obrigatório e deve ter no máximo 120 caracteres.");
            }

            if (item.MessageTemplate is not null && item.MessageTemplate.Trim().Length > 1024)
            {
                return ServiceResult<List<BillingNotificationRuleDto>>.BadRequest(
                    "INVALID_REQUEST",
                    "Texto do template WhatsApp deve ter no máximo 1024 caracteres.");
            }

            entities.Add(new BillingNotificationRule
            {
                AcademyId = academyId,
                TriggerType = triggerType,
                DaysOffset = item.DaysOffset,
                TemplateName = item.TemplateName.Trim(),
                MessageTemplate = string.IsNullOrWhiteSpace(item.MessageTemplate)
                    ? null
                    : item.MessageTemplate.Trim(),
                IsActive = item.IsActive
            });
        }

        await ruleRepository.UpsertRulesAsync(academyId, entities, ct);
        await unitOfWork.SaveChangesAsync(ct);

        var updated = await ruleRepository.ListByAcademyAsync(ct);
        return ServiceResult<List<BillingNotificationRuleDto>>.Ok(
            updated.Select(ToDto).ToList());
    }

    public async Task<ServiceResult<List<NotificationLogDto>>> ListLogsAsync(
        Guid? invoiceId,
        string? status,
        CancellationToken ct = default)
    {
        if (tenantContext.AcademyId is null)
        {
            return ServiceResult<List<NotificationLogDto>>.UnauthorizedEmpty();
        }

        NotificationStatus? parsedStatus = null;
        if (!string.IsNullOrWhiteSpace(status))
        {
            var trimmedStatus = status.Trim();
            if (int.TryParse(trimmedStatus, out _)
                || !Enum.TryParse<NotificationStatus>(trimmedStatus, ignoreCase: true, out var s)
                || !Enum.IsDefined(s))
            {
                return ServiceResult<List<NotificationLogDto>>.BadRequest(
                    "INVALID_REQUEST",
                    $"Status de notificação inválido: '{status}'.");
            }

            parsedStatus = s;
        }

        var logs = await logRepository.ListByAcademyAsync(invoiceId, parsedStatus, ct);
        return ServiceResult<List<NotificationLogDto>>.Ok(logs.Select(ToDto).ToList());
    }

    public async Task<ServiceResult<NotificationLogDto>> ResendForInvoiceAsync(
        Guid invoiceId,
        CancellationToken ct = default)
    {
        if (tenantContext.AcademyId is null)
        {
            return ServiceResult<NotificationLogDto>.UnauthorizedEmpty();
        }

        var invoice = await invoiceRepository.GetByIdWithStudentAndGuardianAsync(invoiceId, ct);
        if (invoice is null)
        {
            return ServiceResult<NotificationLogDto>.NotFound(
                "INVOICE_NOT_FOUND",
                "Fatura não encontrada.");
        }

        if (invoice.Status is InvoiceStatus.Paid or InvoiceStatus.Canceled or InvoiceStatus.Waived)
        {
            return ServiceResult<NotificationLogDto>.Conflict(
                "INVOICE_NOT_ELIGIBLE",
                "Fatura já paga, cancelada ou isenta não é elegível para reenvio.");
        }

        if (invoice.Student is null || invoice.Student.Status == StudentStatus.Anonymized)
        {
            return ServiceResult<NotificationLogDto>.Conflict(
                "INVOICE_NOT_ELIGIBLE",
                "Aluno anonimizado não é elegível para envio de notificações.");
        }

        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var recipientPhone = ResolveRecipientPhone(invoice.Student, today);
        if (string.IsNullOrWhiteSpace(recipientPhone))
        {
            return ServiceResult<NotificationLogDto>.BadRequest(
                "RECIPIENT_PHONE_MISSING",
                "Telefone WhatsApp do destinatário não cadastrado.");
        }

        var rules = await ruleRepository.ListByAcademyAsync(ct);
        var templateName = rules
            .FirstOrDefault(r => r.TriggerType == NotificationTriggerType.BeforeDue)?.TemplateName
            ?? DefaultReminderTemplate;

        var message = BuildBillingMessage(invoice, invoice.Student, recipientPhone, templateName);
        var sendResult = await whatsAppClient.SendBillingTemplateAsync(message, ct);

        var log = new NotificationLog
        {
            AcademyId = invoice.AcademyId,
            InvoiceId = invoice.Id,
            RecipientPhone = recipientPhone,
            TriggerType = NotificationTriggerType.ManualResend,
            ExternalMessageId = sendResult.ExternalMessageId,
            Status = sendResult.Success ? NotificationStatus.Sent : NotificationStatus.Failed,
            ErrorMessage = Truncate(sendResult.ErrorMessage, 500),
            SentAtUtc = DateTime.UtcNow
        };

        await logRepository.AddAsync(log, ct);
        await unitOfWork.SaveChangesAsync(ct);

        return ServiceResult<NotificationLogDto>.Ok(ToDto(log));
    }

    public async Task<int> ProcessDueNotificationsAsync(
        DateOnly today,
        CancellationToken ct = default)
    {
        var activeRules = await ruleRepository.ListActiveAllAcademiesIgnoreFiltersAsync(ct);
        var sentCount = 0;

        foreach (var rule in activeRules)
        {
            if (rule.TriggerType == NotificationTriggerType.ManualResend)
            {
                continue;
            }

            var targetDueDate = today.AddDays(-rule.DaysOffset);
            var eligibleInvoices = await invoiceRepository.ListOpenEligibleForNotificationIgnoreFiltersAsync(
                rule.AcademyId,
                targetDueDate,
                ct);

            foreach (var invoice in eligibleInvoices)
            {
                if (invoice.Status is InvoiceStatus.Paid or InvoiceStatus.Canceled or InvoiceStatus.Waived)
                {
                    continue;
                }

                if (invoice.Student is null || invoice.Student.Status == StudentStatus.Anonymized)
                {
                    continue;
                }

                var alreadySent = await logRepository.ExistsForInvoiceAndTriggerIgnoreFiltersAsync(
                    invoice.Id,
                    rule.TriggerType,
                    ct);
                if (alreadySent)
                {
                    continue;
                }

                var recipientPhone = ResolveRecipientPhone(invoice.Student, today);
                if (string.IsNullOrWhiteSpace(recipientPhone))
                {
                    continue;
                }

                try
                {
                    var message = BuildBillingMessage(invoice, invoice.Student, recipientPhone, rule.TemplateName);
                    var sendResult = await whatsAppClient.SendBillingTemplateAsync(message, ct);

                    var log = new NotificationLog
                    {
                        AcademyId = invoice.AcademyId,
                        InvoiceId = invoice.Id,
                        RecipientPhone = recipientPhone,
                        TriggerType = rule.TriggerType,
                        ExternalMessageId = sendResult.ExternalMessageId,
                        Status = sendResult.Success ? NotificationStatus.Sent : NotificationStatus.Failed,
                        ErrorMessage = Truncate(sendResult.ErrorMessage, 500),
                        SentAtUtc = DateTime.UtcNow
                    };

                    await logRepository.AddAsync(log, ct);
                    await unitOfWork.SaveChangesAsync(ct);

                    if (sendResult.Success)
                    {
                        sentCount++;
                    }
                }
                catch (Exception ex) when (!ct.IsCancellationRequested)
                {
                    try
                    {
                        var failedLog = new NotificationLog
                        {
                            AcademyId = invoice.AcademyId,
                            InvoiceId = invoice.Id,
                            RecipientPhone = recipientPhone,
                            TriggerType = rule.TriggerType,
                            Status = NotificationStatus.Failed,
                            ErrorMessage = Truncate(ex.Message, 500),
                            SentAtUtc = DateTime.UtcNow
                        };

                        await logRepository.AddAsync(failedLog, ct);
                        await unitOfWork.SaveChangesAsync(ct);
                    }
                    catch
                    {
                        // Best-effort failure log; continue processing remaining invoices.
                    }
                }
            }
        }

        return sentCount;
    }

    public async Task<ServiceResult> ProcessMetaStatusWebhookAsync(
        MetaWhatsAppWebhookPayload payload,
        CancellationToken ct = default)
    {
        if (payload?.Entry is null)
        {
            return ServiceResult.Ok();
        }

        var anyUpdated = false;

        foreach (var entry in payload.Entry)
        {
            if (entry.Changes is null)
            {
                continue;
            }

            foreach (var change in entry.Changes)
            {
                var statuses = change.Value?.Statuses;
                if (statuses is null)
                {
                    continue;
                }

                foreach (var statusUpdate in statuses)
                {
                    if (string.IsNullOrWhiteSpace(statusUpdate.Id)
                        || string.IsNullOrWhiteSpace(statusUpdate.Status))
                    {
                        continue;
                    }

                    var mappedStatus = MapMetaStatus(statusUpdate.Status);
                    if (mappedStatus is null)
                    {
                        continue;
                    }

                    var log = await logRepository.GetByExternalMessageIdIgnoreFiltersAsync(
                        statusUpdate.Id.Trim(),
                        ct);
                    if (log is null || !CanTransitionStatus(log.Status, mappedStatus.Value))
                    {
                        continue;
                    }

                    log.Status = mappedStatus.Value;
                    log.UpdatedAtUtc = DateTime.UtcNow;

                    if (statusUpdate.Errors is { Count: > 0 })
                    {
                        var firstError = statusUpdate.Errors[0];
                        var rawError = string.Join(
                            " - ",
                            new[]
                            {
                                firstError.Code?.ToString(CultureInfo.InvariantCulture),
                                firstError.Title,
                                firstError.Message
                            }.Where(s => !string.IsNullOrWhiteSpace(s)));

                        log.ErrorMessage = Truncate(rawError, 500);
                    }

                    anyUpdated = true;
                }
            }
        }

        if (anyUpdated)
        {
            await unitOfWork.SaveChangesAsync(ct);
        }

        return ServiceResult.Ok();
    }

    private static string? ResolveRecipientPhone(Student student, DateOnly today)
    {
        if (student.GuardianUserId.HasValue || IsMinor(student.BirthDate, today))
        {
            var guardianPhone = student.GuardianUser?.PhoneWhatsapp;
            return string.IsNullOrWhiteSpace(guardianPhone) ? null : guardianPhone.Trim();
        }

        var phone = !string.IsNullOrWhiteSpace(student.Phone)
            ? student.Phone
            : student.User?.PhoneWhatsapp;

        return string.IsNullOrWhiteSpace(phone) ? null : phone.Trim();
    }

    private static bool IsMinor(DateOnly birthDate, DateOnly today)
    {
        var age = today.Year - birthDate.Year;
        if (birthDate > today.AddYears(-age))
        {
            age--;
        }

        return age < 18;
    }

    private static WhatsAppBillingMessage BuildBillingMessage(
        Invoice invoice,
        Student student,
        string recipientPhone,
        string templateName)
    {
        var amountFormatted = (invoice.AmountCents / 100m).ToString("C", PtBrCulture);
        var dueDateFormatted = invoice.DueDate.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture);

        return new WhatsAppBillingMessage(
            RecipientPhone: recipientPhone,
            TemplateName: templateName,
            StudentName: student.FullName,
            AmountFormattedBrl: amountFormatted,
            DueDateFormattedBr: dueDateFormatted,
            BoletoUrl: invoice.BoletoUrl,
            BoletoBarcode: invoice.BoletoBarcode,
            PixCopyPaste: invoice.PixCopyPaste);
    }

    private static bool CanTransitionStatus(NotificationStatus current, NotificationStatus next)
    {
        if (current is NotificationStatus.Read or NotificationStatus.Failed)
        {
            return false;
        }

        if (next == NotificationStatus.Failed)
        {
            return current is NotificationStatus.Queued or NotificationStatus.Sent;
        }

        return GetDeliveryRank(next) > GetDeliveryRank(current);
    }

    private static int GetDeliveryRank(NotificationStatus status) =>
        status switch
        {
            NotificationStatus.Queued => 0,
            NotificationStatus.Sent => 1,
            NotificationStatus.Delivered => 2,
            NotificationStatus.Read => 3,
            _ => -1
        };

    private static NotificationStatus? MapMetaStatus(string rawStatus) =>
        rawStatus.Trim().ToLowerInvariant() switch
        {
            "sent" => NotificationStatus.Sent,
            "delivered" => NotificationStatus.Delivered,
            "read" => NotificationStatus.Read,
            "failed" => NotificationStatus.Failed,
            _ => null
        };

    private static string? Truncate(string? value, int maxLength)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        var trimmed = value.Trim();
        return trimmed.Length <= maxLength ? trimmed : trimmed[..maxLength];
    }

    private static BillingNotificationRuleDto ToDto(BillingNotificationRule rule) =>
        new(
            rule.Id,
            rule.TriggerType.ToString(),
            rule.DaysOffset,
            rule.TemplateName,
            rule.IsActive,
            rule.MessageTemplate);

    private static NotificationLogDto ToDto(NotificationLog log) =>
        new(
            log.Id,
            log.InvoiceId,
            log.RecipientPhone,
            log.TriggerType.ToString(),
            log.ExternalMessageId,
            log.Status.ToString(),
            log.ErrorMessage,
            log.SentAtUtc,
            log.UpdatedAtUtc);
}
