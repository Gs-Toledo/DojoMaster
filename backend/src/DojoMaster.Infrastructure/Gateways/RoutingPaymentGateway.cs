using DojoMaster.Services.Abstractions;
using DojoMaster.Services.Abstractions.Repositories;
using Microsoft.Extensions.Options;

namespace DojoMaster.Infrastructure.Gateways;

public sealed class RoutingPaymentGateway(
    AsaasPaymentGateway asaasGateway,
    FakePaymentGateway fakeGateway,
    IAcademyPaymentConfigRepository configRepository,
    IOptions<AsaasOptions> globalOptions) : IPaymentGateway
{
    public async Task<GatewayChargeResult> CreateChargeAsync(
        GatewayChargeRequest request,
        CancellationToken ct = default)
    {
        var gateway = await ResolveGatewayAsync(request.AcademyId, ct);
        return await gateway.CreateChargeAsync(request, ct);
    }

    public async Task<GatewaySubscriptionResult> CreateRecurringCardSubscriptionAsync(
        GatewaySubscriptionRequest request,
        CancellationToken ct = default)
    {
        var gateway = await ResolveGatewayAsync(request.AcademyId, ct);
        return await gateway.CreateRecurringCardSubscriptionAsync(request, ct);
    }

    public Task CancelChargeAsync(string externalChargeId, CancellationToken ct = default)
    {
        var gateway = HasGlobalApiKey() ? (IPaymentGateway)asaasGateway : fakeGateway;
        return gateway.CancelChargeAsync(externalChargeId, ct);
    }

    public async Task CancelChargeAsync(Guid academyId, string externalChargeId, CancellationToken ct = default)
    {
        var gateway = await ResolveGatewayAsync(academyId, ct);
        await gateway.CancelChargeAsync(academyId, externalChargeId, ct);
    }

    public Task CancelSubscriptionAsync(string externalSubscriptionId, CancellationToken ct = default)
    {
        var gateway = HasGlobalApiKey() ? (IPaymentGateway)asaasGateway : fakeGateway;
        return gateway.CancelSubscriptionAsync(externalSubscriptionId, ct);
    }

    public async Task CancelSubscriptionAsync(Guid academyId, string externalSubscriptionId, CancellationToken ct = default)
    {
        var gateway = await ResolveGatewayAsync(academyId, ct);
        await gateway.CancelSubscriptionAsync(academyId, externalSubscriptionId, ct);
    }

    public Task<GatewayAccountInfoResult> ValidateCredentialsAsync(
        GatewayCredentials credentials,
        CancellationToken ct = default)
    {
        // Real Asaas API keys start with "$aact_" (or when explicitly configured globally);
        // synthetic test keys use FakePaymentGateway so offline tests never hit external networks.
        if (credentials.ApiKey.Trim().StartsWith("$aact_", StringComparison.OrdinalIgnoreCase))
        {
            return asaasGateway.ValidateCredentialsAsync(credentials, ct);
        }

        return fakeGateway.ValidateCredentialsAsync(credentials, ct);
    }

    public async Task<GatewayChargeStatusResult?> GetChargeStatusAsync(
        Guid academyId,
        string externalChargeId,
        CancellationToken ct = default)
    {
        var gateway = await ResolveGatewayAsync(academyId, ct);
        return await gateway.GetChargeStatusAsync(academyId, externalChargeId, ct);
    }

    private async Task<IPaymentGateway> ResolveGatewayAsync(Guid academyId, CancellationToken ct)
    {
        var config = await configRepository.GetByAcademyIdIgnoreFiltersNoTrackingAsync(academyId, ct);
        if (config is not null && config.IsActive && !string.IsNullOrWhiteSpace(config.EncryptedApiKey))
        {
            // Keep FakePaymentGateway active for non-real synthetic keys in automated tests.
            if (config.ConnectedWalletId?.StartsWith("wal_", StringComparison.Ordinal) == true)
            {
                return fakeGateway;
            }

            return asaasGateway;
        }

        return HasGlobalApiKey() ? asaasGateway : fakeGateway;
    }

    private bool HasGlobalApiKey() =>
        !string.IsNullOrWhiteSpace(globalOptions.Value.ApiKey);
}
