using DojoMaster.Domain.Enums;

namespace DojoMaster.Services.DTOs;

public sealed record PlanDto(
    Guid Id,
    string Name,
    PlanType PlanType,
    int AmountCents,
    decimal FinePercent,
    decimal InterestPercentMonth,
    bool IsActive,
    DateTime CreatedAtUtc);

public sealed record CreatePlanRequest(
    string Name,
    PlanType PlanType,
    int AmountCents,
    decimal? FinePercent = null,
    decimal? InterestPercentMonth = null);

public sealed record UpdatePlanRequest(
    string Name,
    PlanType PlanType,
    int AmountCents,
    decimal? FinePercent = null,
    decimal? InterestPercentMonth = null,
    bool? IsActive = null);

public sealed record InvoiceDto(
    Guid Id,
    Guid StudentId,
    Guid? SubscriptionId,
    string? ExternalChargeId,
    int AmountCents,
    int? PaidAmountCents,
    DateOnly DueDate,
    string Status,
    string? BoletoUrl,
    string? BoletoBarcode,
    string? PixCopyPaste,
    DateTime? PaidAtUtc,
    string? ManualPaymentMethod,
    string? CanceledReason,
    string? Description = null);

public sealed record SubscriptionDto(
    Guid Id,
    Guid StudentId,
    Guid PlanId,
    PaymentMethodPreference PaymentMethod,
    string? ExternalSubscriptionId,
    int AmountCents,
    int DiscountCents,
    int NetAmountCents,
    int DueDay,
    decimal FinePercent,
    decimal InterestPercentMonth,
    string Status,
    DateTime CreatedAtUtc,
    InvoiceDto? InitialInvoice = null);

public sealed record CreateSubscriptionRequest(
    Guid StudentId,
    Guid PlanId,
    PaymentMethodPreference PaymentMethod,
    int DiscountCents,
    int DueDay,
    DateOnly? FirstDueDate,
    string? CreditCardToken);

public sealed record UpdateSubscriptionRequest(
    Guid? PlanId = null,
    PaymentMethodPreference? PaymentMethod = null,
    int? DueDay = null,
    int? DiscountCents = null,
    string? CreditCardToken = null);

public sealed record CancelSubscriptionRequest(
    string? Reason = null,
    bool CancelOpenInvoices = true);

public sealed record CreateStandaloneInvoiceRequest(
    Guid StudentId,
    int AmountCents,
    DateOnly DueDate,
    PaymentMethodPreference PaymentMethod,
    string Description);

public sealed record ManualPayInvoiceRequest(
    string PaymentMethod,
    int? PaidAmountCents);

public sealed record WaiveInvoiceRequest(
    string Reason);

public sealed record StudentFinancialSummaryDto(
    bool IsUpToDate,
    int OpenInvoicesCount,
    int OverdueInvoicesCount,
    IReadOnlyList<InvoiceDto> OpenInvoices);
