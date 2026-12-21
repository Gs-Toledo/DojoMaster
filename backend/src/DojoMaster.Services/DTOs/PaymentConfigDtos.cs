using DojoMaster.Domain.Enums;

namespace DojoMaster.Services.DTOs;

public sealed record PaymentConfigAuditLogDto(
    Guid Id,
    Guid ChangedByUserId,
    string Action,
    string? PreviousAccountSummary,
    string? NewAccountSummary,
    DateTime CreatedAtUtc);

public sealed record AcademyPaymentConfigDto(
    bool IsConfigured,
    bool UsingGlobalFallback,
    string Provider,
    PaymentGatewayEnvironment Environment,
    string? ApiKeyMasked,
    string? ConnectedAccountName,
    string? ConnectedAccountDocument,
    string? ConnectedWalletId,
    bool IsActive,
    string WebhookUrl,
    string? WebhookTokenMasked,
    DateTime? LastTestedAtUtc,
    DateTime? UpdatedAtUtc,
    IReadOnlyList<PaymentConfigAuditLogDto> AuditLogs,
    string? RevealedWebhookToken = null);

public sealed record TestPaymentConfigRequest(
    PaymentGatewayEnvironment Environment,
    string? ApiKey = null);

public sealed record TestPaymentConfigResponse(
    bool IsValid,
    string? AccountName,
    string? MaskedDocument,
    string? WalletId,
    string? ErrorMessage = null);

public sealed record UpsertPaymentConfigRequest(
    PaymentGatewayEnvironment Environment,
    string ApiKey,
    string CurrentPassword);

public sealed record RotateWebhookTokenRequest(
    string CurrentPassword);

public sealed record RotateWebhookTokenResponse(
    string WebhookUrl,
    string WebhookToken,
    string WebhookTokenMasked);
