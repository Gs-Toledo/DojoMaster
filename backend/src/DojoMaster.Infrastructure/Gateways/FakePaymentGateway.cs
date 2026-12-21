using System.Collections.Concurrent;
using DojoMaster.Domain.Enums;
using DojoMaster.Services.Abstractions;

namespace DojoMaster.Infrastructure.Gateways;

public sealed class FakePaymentGateway : IPaymentGateway
{
    private readonly ConcurrentQueue<string> _canceledChargeIds = new();
    private readonly ConcurrentQueue<string> _canceledSubscriptionIds = new();
    private readonly ConcurrentDictionary<string, GatewayChargeStatusResult> _chargeStatusOverrides = new();

    public IReadOnlyCollection<string> CanceledChargeIds => _canceledChargeIds.ToArray();
    public IReadOnlyCollection<string> CanceledSubscriptionIds => _canceledSubscriptionIds.ToArray();

    public void SetChargeStatusOverride(string externalChargeId, GatewayChargeStatusResult status) =>
        _chargeStatusOverrides[externalChargeId] = status;

    public Task<GatewayChargeResult> CreateChargeAsync(
        GatewayChargeRequest request,
        CancellationToken ct = default)
    {
        var token = request.InvoiceId.ToString("N");
        var externalChargeId = $"chg_{token}";
        var customerId = string.IsNullOrWhiteSpace(request.ExternalCustomerId)
            ? $"cus_{request.StudentId:N}"
            : request.ExternalCustomerId;

        var isBolix = request.PaymentMethod == PaymentMethodPreference.BoletoBolix;
        var boletoUrl = isBolix
            ? $"https://sandbox.pagamentos.dojomaster.local/boleto/{token}.pdf"
            : null;
        var boletoBarcode = isBolix
            ? $"34191.79001 01043.510047 91020.150008 1 {request.AmountCents:D10}"
            : null;
        var pixCopyPaste = $"00020126580014BR.GOV.BCB.PIX0136{request.InvoiceId:D}5204000053039865406{request.AmountCents / 100m:0.00}5802BR5910DOJOMASTER6009SAO PAULO6304ABCD";

        return Task.FromResult(new GatewayChargeResult(
            ExternalChargeId: externalChargeId,
            BoletoUrl: boletoUrl,
            BoletoBarcode: boletoBarcode,
            PixCopyPaste: pixCopyPaste,
            ExternalCustomerId: customerId));
    }

    public Task<GatewaySubscriptionResult> CreateRecurringCardSubscriptionAsync(
        GatewaySubscriptionRequest request,
        CancellationToken ct = default)
    {
        var token = request.SubscriptionId.ToString("N");
        var customerId = string.IsNullOrWhiteSpace(request.ExternalCustomerId)
            ? $"cus_{request.StudentId:N}"
            : request.ExternalCustomerId;

        return Task.FromResult(new GatewaySubscriptionResult(
            ExternalSubscriptionId: $"sub_{token}",
            InitialExternalChargeId: $"chg_sub_{token}",
            ExternalCustomerId: customerId));
    }

    public Task CancelChargeAsync(string externalChargeId, CancellationToken ct = default)
    {
        _canceledChargeIds.Enqueue(externalChargeId);
        return Task.CompletedTask;
    }

    public Task CancelSubscriptionAsync(string externalSubscriptionId, CancellationToken ct = default)
    {
        _canceledSubscriptionIds.Enqueue(externalSubscriptionId);
        return Task.CompletedTask;
    }

    public Task<GatewayAccountInfoResult> ValidateCredentialsAsync(
        GatewayCredentials credentials,
        CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(credentials.ApiKey)
            || credentials.ApiKey.Contains("invalid", StringComparison.OrdinalIgnoreCase))
        {
            return Task.FromResult(new GatewayAccountInfoResult(
                IsValid: false,
                AccountName: null,
                MaskedDocument: null,
                WalletId: null,
                ErrorMessage: "Chave de API inválida no Asaas."));
        }

        return Task.FromResult(new GatewayAccountInfoResult(
            IsValid: true,
            AccountName: credentials.Environment == PaymentGatewayEnvironment.Sandbox
                ? "Academia Teste Sandbox Ltda"
                : "Academia Produção Oficial Ltda",
            MaskedDocument: "**.***.***/0001-99",
            WalletId: $"wal_{credentials.ApiKey[^4..]}"));
    }

    public Task<GatewayChargeStatusResult?> GetChargeStatusAsync(
        Guid academyId,
        string externalChargeId,
        CancellationToken ct = default)
    {
        if (_chargeStatusOverrides.TryGetValue(externalChargeId, out var status))
        {
            return Task.FromResult<GatewayChargeStatusResult?>(status);
        }

        return Task.FromResult<GatewayChargeStatusResult?>(
            new GatewayChargeStatusResult(externalChargeId, "PENDING", null, null));
    }
}
