using DojoMaster.Domain.Enums;

namespace DojoMaster.Services.Abstractions;

public sealed record GatewayChargeRequest(
    Guid AcademyId,
    Guid StudentId,
    Guid InvoiceId,
    string CustomerName,
    string? CustomerCpf,
    string? CustomerEmail,
    int AmountCents,
    DateOnly DueDate,
    PaymentMethodPreference PaymentMethod,
    decimal FinePercent,
    decimal InterestPercentMonth);

public sealed record GatewayChargeResult(
    string ExternalChargeId,
    string? BoletoUrl,
    string? BoletoBarcode,
    string? PixCopyPaste);

public sealed record GatewaySubscriptionRequest(
    Guid AcademyId,
    Guid StudentId,
    Guid SubscriptionId,
    string CustomerName,
    string? CustomerCpf,
    string? CustomerEmail,
    int AmountCents,
    int DueDay,
    string? CreditCardToken,
    PlanType PlanType = PlanType.Mensal);

public sealed record GatewaySubscriptionResult(
    string ExternalSubscriptionId,
    string? InitialExternalChargeId);

public interface IPaymentGateway
{
    Task<GatewayChargeResult> CreateChargeAsync(
        GatewayChargeRequest request,
        CancellationToken ct = default);

    Task<GatewaySubscriptionResult> CreateRecurringCardSubscriptionAsync(
        GatewaySubscriptionRequest request,
        CancellationToken ct = default);

    Task CancelChargeAsync(
        string externalChargeId,
        CancellationToken ct = default);

    Task CancelSubscriptionAsync(
        string externalSubscriptionId,
        CancellationToken ct = default);
}
