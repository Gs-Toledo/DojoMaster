using DojoMaster.Domain.Entities;
using DojoMaster.Domain.Enums;
using DojoMaster.Services.Abstractions;
using DojoMaster.Services.Abstractions.Repositories;
using DojoMaster.Services.Common;
using DojoMaster.Services.DTOs;

namespace DojoMaster.Services.Services;

public interface IPaymentWebhookService
{
    Task<ServiceResult<WebhookProcessResult>> ProcessAsaasEventAsync(
        AsaasWebhookPayload payload,
        CancellationToken ct = default);
}

public sealed class PaymentWebhookService(
    IWebhookEventRepository webhookEventRepository,
    IInvoiceRepository invoiceRepository,
    IUnitOfWork unitOfWork) : IPaymentWebhookService
{
    public const string AsaasProvider = "Asaas";

    public async Task<ServiceResult<WebhookProcessResult>> ProcessAsaasEventAsync(
        AsaasWebhookPayload payload,
        CancellationToken ct = default)
    {
        if (payload is null
            || string.IsNullOrWhiteSpace(payload.Id)
            || string.IsNullOrWhiteSpace(payload.Event)
            || payload.Payment is null
            || string.IsNullOrWhiteSpace(payload.Payment.Id))
        {
            return ServiceResult<WebhookProcessResult>.BadRequest(
                "INVALID_WEBHOOK_PAYLOAD",
                "Payload do webhook Asaas inválido.");
        }

        var externalEventId = payload.Id.Trim();
        var eventName = payload.Event.Trim();
        var externalChargeId = payload.Payment.Id.Trim();

        var alreadyExists = await webhookEventRepository.ExistsAsync(
            AsaasProvider,
            externalEventId,
            ct);

        if (alreadyExists)
        {
            return ServiceResult<WebhookProcessResult>.Ok(
                new WebhookProcessResult(
                    AlreadyProcessed: true,
                    UpdatedInvoiceStatus: null));
        }

        var invoice = await invoiceRepository.GetByExternalChargeIdIgnoreFiltersAsync(
            externalChargeId,
            ct);

        if (invoice is null)
        {
            return ServiceResult<WebhookProcessResult>.NotFound(
                "INVOICE_NOT_FOUND",
                "Fatura não encontrada para a cobrança informada.");
        }

        var normalizedEvent = eventName.ToUpperInvariant();
        switch (normalizedEvent)
        {
            case "PAYMENT_CONFIRMED":
            case "PAYMENT_RECEIVED":
                if (invoice.Status is InvoiceStatus.Pending or InvoiceStatus.Overdue)
                {
                    invoice.Status = InvoiceStatus.Paid;
                    invoice.PaidAmountCents = (int)Math.Round(
                        payload.Payment.Value * 100m,
                        MidpointRounding.AwayFromZero);
                    var paidAt = payload.Payment.ConfirmedDate ?? payload.Payment.PaymentDate;
                    invoice.PaidAtUtc = paidAt switch
                    {
                        null => DateTime.UtcNow,
                        { Kind: DateTimeKind.Utc } dt => dt,
                        { Kind: DateTimeKind.Local } dt => dt.ToUniversalTime(),
                        DateTime dt => DateTime.SpecifyKind(dt, DateTimeKind.Utc)
                    };
                }
                break;

            case "PAYMENT_OVERDUE":
                if (invoice.Status == InvoiceStatus.Pending)
                {
                    invoice.Status = InvoiceStatus.Overdue;
                }
                break;

            case "PAYMENT_DELETED":
                if (invoice.Status is InvoiceStatus.Pending or InvoiceStatus.Overdue)
                {
                    invoice.Status = InvoiceStatus.Canceled;
                    invoice.CanceledReason = $"Webhook Asaas: {eventName}";
                }
                break;

            case "PAYMENT_REFUNDED":
                if (invoice.Status is InvoiceStatus.Paid or InvoiceStatus.Pending or InvoiceStatus.Overdue)
                {
                    invoice.Status = InvoiceStatus.Canceled;
                    invoice.CanceledReason = "Webhook Asaas: PAYMENT_REFUNDED";
                }
                break;
        }

        webhookEventRepository.Add(new WebhookEvent
        {
            Provider = AsaasProvider,
            ExternalEventId = externalEventId,
            EventType = eventName,
            ProcessedAtUtc = DateTime.UtcNow
        });

        await unitOfWork.SaveChangesAsync(ct);

        return ServiceResult<WebhookProcessResult>.Ok(
            new WebhookProcessResult(
                AlreadyProcessed: false,
                UpdatedInvoiceStatus: invoice.Status.ToString()));
    }
}
