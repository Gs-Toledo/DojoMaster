using DojoMaster.Domain.Enums;

namespace DojoMaster.Services.Abstractions;

public sealed record GatewayCredentials(
    PaymentGatewayEnvironment Environment,
    string ApiKey);

public sealed record GatewayAccountInfoResult(
    bool IsValid,
    string? AccountName,
    string? MaskedDocument,
    string? WalletId,
    string? ErrorMessage = null);

public sealed record GatewayChargeStatusResult(
    string ExternalChargeId,
    string Status,
    int? PaidAmountCents,
    DateTime? PaidAtUtc);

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
    decimal InterestPercentMonth,
    string? ExternalCustomerId = null);

public sealed record GatewayChargeResult(
    string ExternalChargeId,
    string? BoletoUrl,
    string? BoletoBarcode,
    string? PixCopyPaste,
    string? ExternalCustomerId = null);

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
    PlanType PlanType = PlanType.Mensal,
    string? ExternalCustomerId = null);

public sealed record GatewaySubscriptionResult(
    string ExternalSubscriptionId,
    string? InitialExternalChargeId,
    string? ExternalCustomerId = null);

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

    Task CancelChargeAsync(
        Guid academyId,
        string externalChargeId,
        CancellationToken ct = default) => CancelChargeAsync(externalChargeId, ct);

    Task CancelSubscriptionAsync(
        string externalSubscriptionId,
        CancellationToken ct = default);

    Task CancelSubscriptionAsync(
        Guid academyId,
        string externalSubscriptionId,
        CancellationToken ct = default) => CancelSubscriptionAsync(externalSubscriptionId, ct);

    Task<GatewayAccountInfoResult> ValidateCredentialsAsync(
        GatewayCredentials credentials,
        CancellationToken ct = default);

    Task<GatewayChargeStatusResult?> GetChargeStatusAsync(
        Guid academyId,
        string externalChargeId,
        CancellationToken ct = default);
}
