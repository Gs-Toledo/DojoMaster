namespace DojoMaster.Services.DTOs;

public sealed record AsaasWebhookPayload(
    string Id,
    string Event,
    AsaasWebhookPayment? Payment);

public sealed record AsaasWebhookPayment(
    string Id,
    decimal Value,
    decimal? NetValue,
    string? Status,
    DateTime? PaymentDate,
    DateTime? ConfirmedDate);

public sealed record WebhookProcessResult(
    bool AlreadyProcessed,
    string? UpdatedInvoiceStatus);
