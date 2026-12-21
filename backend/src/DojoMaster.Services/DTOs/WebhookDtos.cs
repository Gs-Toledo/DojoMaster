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
    DateTime? ConfirmedDate,
    string? Subscription = null,
    DateOnly? DueDate = null,
    string? InvoiceUrl = null,
    string? BankSlipUrl = null);

public sealed record WebhookProcessResult(
    bool AlreadyProcessed,
    string? UpdatedInvoiceStatus);
