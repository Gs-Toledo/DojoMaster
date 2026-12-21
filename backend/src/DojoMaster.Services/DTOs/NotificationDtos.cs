namespace DojoMaster.Services.DTOs;

public sealed record BillingNotificationRuleDto(
    Guid Id,
    string TriggerType,
    int DaysOffset,
    string TemplateName,
    bool IsActive,
    string? MessageTemplate = null);

public sealed record UpsertNotificationRuleItem(
    string TriggerType,
    int DaysOffset,
    string TemplateName,
    bool IsActive,
    string? MessageTemplate = null);

public sealed record UpsertNotificationRulesRequest(
    IReadOnlyList<UpsertNotificationRuleItem> Rules);

public sealed record NotificationLogDto(
    Guid Id,
    Guid InvoiceId,
    string RecipientPhone,
    string TriggerType,
    string? ExternalMessageId,
    string Status,
    string? ErrorMessage,
    DateTime SentAtUtc,
    DateTime? UpdatedAtUtc);

public sealed record MetaWhatsAppWebhookPayload(
    string? Object,
    IReadOnlyList<MetaWhatsAppWebhookEntry>? Entry);

public sealed record MetaWhatsAppWebhookEntry(
    string? Id,
    IReadOnlyList<MetaWhatsAppWebhookChange>? Changes);

public sealed record MetaWhatsAppWebhookChange(
    string? Field,
    MetaWhatsAppWebhookValue? Value);

public sealed record MetaWhatsAppWebhookValue(
    IReadOnlyList<MetaWhatsAppStatusUpdate>? Statuses);

public sealed record MetaWhatsAppStatusUpdate(
    string? Id,
    string? Status,
    string? Timestamp = null,
    string? RecipientId = null,
    IReadOnlyList<MetaWhatsAppError>? Errors = null);

public sealed record MetaWhatsAppError(
    int? Code,
    string? Title,
    string? Message);
