using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using DojoMaster.Domain.Enums;
using DojoMaster.Services.Abstractions;
using DojoMaster.Services.Abstractions.Repositories;
using Microsoft.Extensions.Options;

namespace DojoMaster.Infrastructure.Gateways;

public sealed class AsaasPaymentGateway(
    HttpClient httpClient,
    IOptions<AsaasOptions> options,
    IAcademyPaymentConfigRepository? configRepository = null,
    ISecretProtector? secretProtector = null) : IPaymentGateway
{
    public const string SandboxBaseUrl = "https://sandbox.asaas.com/api/v3";
    public const string ProductionBaseUrl = "https://api.asaas.com/api/v3";

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };

    private readonly AsaasOptions _options = options.Value;

    public async Task<GatewayChargeResult> CreateChargeAsync(
        GatewayChargeRequest request,
        CancellationToken ct = default)
    {
        var creds = await ResolveCredentialsAsync(request.AcademyId, ct);
        var customerId = await ResolveOrCreateCustomerAsync(
            creds,
            request.ExternalCustomerId,
            request.CustomerName,
            request.CustomerCpf,
            request.CustomerEmail,
            phone: null,
            ct);

        var billingType = request.PaymentMethod == PaymentMethodPreference.Pix
            ? "PIX"
            : "BOLETO";

        var paymentPayload = new
        {
            customer = customerId,
            billingType,
            value = Math.Round(request.AmountCents / 100m, 2, MidpointRounding.AwayFromZero),
            dueDate = request.DueDate.ToString("yyyy-MM-dd"),
            externalReference = request.InvoiceId.ToString("D"),
            fine = new { value = request.FinePercent },
            interest = new { value = request.InterestPercentMonth }
        };

        using var paymentResponse = await SendJsonAsync(creds, HttpMethod.Post, "payments", paymentPayload, ct);
        paymentResponse.EnsureSuccessStatusCode();

        var payment = await paymentResponse.Content.ReadFromJsonAsync<AsaasPaymentResponse>(JsonOptions, ct)
            ?? throw new InvalidOperationException("Resposta inválida do Asaas ao criar cobrança.");

        string? pixCopyPaste = null;
        using (var pixResponse = await SendAsync(creds, HttpMethod.Get, $"payments/{payment.Id}/pixQrCode", ct))
        {
            if (pixResponse.IsSuccessStatusCode)
            {
                var pix = await pixResponse.Content.ReadFromJsonAsync<AsaasPixQrCodeResponse>(JsonOptions, ct);
                pixCopyPaste = pix?.Payload;
            }
        }

        string? boletoBarcode = null;
        if (string.Equals(billingType, "BOLETO", StringComparison.Ordinal))
        {
            using var idFieldResponse = await SendAsync(creds, HttpMethod.Get, $"payments/{payment.Id}/identificationField", ct);
            if (idFieldResponse.IsSuccessStatusCode)
            {
                var idField = await idFieldResponse.Content.ReadFromJsonAsync<AsaasIdentificationFieldResponse>(JsonOptions, ct);
                boletoBarcode = idField?.IdentificationField;
            }
        }

        return new GatewayChargeResult(
            ExternalChargeId: payment.Id,
            BoletoUrl: payment.BankSlipUrl ?? payment.InvoiceUrl,
            BoletoBarcode: boletoBarcode,
            PixCopyPaste: pixCopyPaste,
            ExternalCustomerId: customerId);
    }

    public async Task<GatewaySubscriptionResult> CreateRecurringCardSubscriptionAsync(
        GatewaySubscriptionRequest request,
        CancellationToken ct = default)
    {
        var creds = await ResolveCredentialsAsync(request.AcademyId, ct);
        var customerId = await ResolveOrCreateCustomerAsync(
            creds,
            request.ExternalCustomerId,
            request.CustomerName,
            request.CustomerCpf,
            request.CustomerEmail,
            phone: null,
            ct);

        var cycle = request.PlanType switch
        {
            PlanType.Trimestral => "QUARTERLY",
            PlanType.Anual => "YEARLY",
            _ => "MONTHLY"
        };

        var nextDueDate = ComputeNextDueDate(request.DueDay);

        var subscriptionPayload = new
        {
            customer = customerId,
            billingType = "CREDIT_CARD",
            value = Math.Round(request.AmountCents / 100m, 2, MidpointRounding.AwayFromZero),
            nextDueDate = nextDueDate.ToString("yyyy-MM-dd"),
            cycle,
            externalReference = request.SubscriptionId.ToString("D"),
            creditCardToken = request.CreditCardToken
        };

        using var response = await SendJsonAsync(creds, HttpMethod.Post, "subscriptions", subscriptionPayload, ct);
        response.EnsureSuccessStatusCode();

        var created = await response.Content.ReadFromJsonAsync<AsaasSubscriptionResponse>(JsonOptions, ct)
            ?? throw new InvalidOperationException("Resposta inválida do Asaas ao criar assinatura.");

        return new GatewaySubscriptionResult(
            ExternalSubscriptionId: created.Id,
            InitialExternalChargeId: created.InitialPaymentId,
            ExternalCustomerId: customerId);
    }

    public Task CancelChargeAsync(string externalChargeId, CancellationToken ct = default) =>
        CancelChargeInternalAsync(ResolveGlobalCredentials(), externalChargeId, ct);

    public async Task CancelChargeAsync(Guid academyId, string externalChargeId, CancellationToken ct = default)
    {
        var creds = await ResolveCredentialsAsync(academyId, ct);
        await CancelChargeInternalAsync(creds, externalChargeId, ct);
    }

    public Task CancelSubscriptionAsync(string externalSubscriptionId, CancellationToken ct = default) =>
        CancelSubscriptionInternalAsync(ResolveGlobalCredentials(), externalSubscriptionId, ct);

    public async Task CancelSubscriptionAsync(Guid academyId, string externalSubscriptionId, CancellationToken ct = default)
    {
        var creds = await ResolveCredentialsAsync(academyId, ct);
        await CancelSubscriptionInternalAsync(creds, externalSubscriptionId, ct);
    }

    public async Task<GatewayAccountInfoResult> ValidateCredentialsAsync(
        GatewayCredentials credentials,
        CancellationToken ct = default)
    {
        var resolved = new ResolvedAsaasCredentials(
            credentials.Environment == PaymentGatewayEnvironment.Production ? ProductionBaseUrl : SandboxBaseUrl,
            credentials.ApiKey.Trim());

        try
        {
            using var infoResp = await SendAsync(resolved, HttpMethod.Get, "myAccount/commercialInfo", ct);
            if (infoResp.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden)
            {
                return new GatewayAccountInfoResult(
                    false,
                    null,
                    null,
                    null,
                    "Chave de API rejeitada pelo Asaas. Verifique se a chave corresponde ao ambiente selecionado (Sandbox ou Produção).");
            }

            if (!infoResp.IsSuccessStatusCode)
            {
                return new GatewayAccountInfoResult(
                    false,
                    null,
                    null,
                    null,
                    $"Falha ao validar credenciais no Asaas (HTTP {(int)infoResp.StatusCode}).");
            }

            var info = await infoResp.Content.ReadFromJsonAsync<AsaasCommercialInfoResponse>(JsonOptions, ct);
            string? walletId = null;

            using var walletResp = await SendAsync(resolved, HttpMethod.Get, "wallets", ct);
            if (walletResp.IsSuccessStatusCode)
            {
                var wallets = await walletResp.Content.ReadFromJsonAsync<AsaasWalletListResponse>(JsonOptions, ct);
                walletId = wallets?.Data?.FirstOrDefault()?.Id;
            }

            var accountName = !string.IsNullOrWhiteSpace(info?.TradingName)
                ? info.TradingName
                : !string.IsNullOrWhiteSpace(info?.CompanyName)
                    ? info.CompanyName
                    : info?.Name;

            return new GatewayAccountInfoResult(
                IsValid: true,
                AccountName: accountName,
                MaskedDocument: MaskDocument(info?.CpfCnpj),
                WalletId: walletId);
        }
        catch (HttpRequestException)
        {
            return new GatewayAccountInfoResult(
                false,
                null,
                null,
                null,
                "Não foi possível conectar aos servidores do Asaas. Verifique a conexão e tente novamente.");
        }
    }

    public async Task<GatewayChargeStatusResult?> GetChargeStatusAsync(
        Guid academyId,
        string externalChargeId,
        CancellationToken ct = default)
    {
        var creds = await ResolveCredentialsAsync(academyId, ct);
        using var resp = await SendAsync(creds, HttpMethod.Get, $"payments/{Uri.EscapeDataString(externalChargeId)}", ct);
        if (resp.StatusCode == HttpStatusCode.NotFound)
        {
            return null;
        }

        resp.EnsureSuccessStatusCode();
        var payment = await resp.Content.ReadFromJsonAsync<AsaasPaymentStatusResponse>(JsonOptions, ct);
        if (payment is null)
        {
            return null;
        }

        var paidCents = payment.Value.HasValue
            ? (int)Math.Round(payment.Value.Value * 100m, MidpointRounding.AwayFromZero)
            : (int?)null;

        var rawPaidDate = payment.ConfirmedDate ?? payment.PaymentDate;
        DateTime? paidAtUtc = rawPaidDate switch
        {
            null => null,
            { Kind: DateTimeKind.Utc } dt => dt,
            { Kind: DateTimeKind.Local } dt => dt.ToUniversalTime(),
            DateTime dt => DateTime.SpecifyKind(dt, DateTimeKind.Utc)
        };

        return new GatewayChargeStatusResult(
            payment.Id,
            payment.Status ?? "PENDING",
            paidCents,
            paidAtUtc);
    }

    private async Task CancelChargeInternalAsync(
        ResolvedAsaasCredentials creds,
        string externalChargeId,
        CancellationToken ct)
    {
        using var response = await SendAsync(creds, HttpMethod.Delete, $"payments/{Uri.EscapeDataString(externalChargeId)}", ct);
        if (response.StatusCode != HttpStatusCode.NotFound)
        {
            response.EnsureSuccessStatusCode();
        }
    }

    private async Task CancelSubscriptionInternalAsync(
        ResolvedAsaasCredentials creds,
        string externalSubscriptionId,
        CancellationToken ct)
    {
        using var response = await SendAsync(creds, HttpMethod.Delete, $"subscriptions/{Uri.EscapeDataString(externalSubscriptionId)}", ct);
        if (response.StatusCode != HttpStatusCode.NotFound)
        {
            response.EnsureSuccessStatusCode();
        }
    }

    private async Task<string> ResolveOrCreateCustomerAsync(
        ResolvedAsaasCredentials creds,
        string? existingExternalCustomerId,
        string name,
        string? cpf,
        string? email,
        string? phone,
        CancellationToken ct)
    {
        if (!string.IsNullOrWhiteSpace(existingExternalCustomerId))
        {
            return existingExternalCustomerId.Trim();
        }

        if (!string.IsNullOrWhiteSpace(cpf))
        {
            using var lookup = await SendAsync(
                creds,
                HttpMethod.Get,
                $"customers?cpfCnpj={Uri.EscapeDataString(cpf.Trim())}&limit=1",
                ct);
            if (lookup.IsSuccessStatusCode)
            {
                var found = await lookup.Content.ReadFromJsonAsync<AsaasCustomerListResponse>(JsonOptions, ct);
                var existingId = found?.Data?.FirstOrDefault()?.Id;
                if (!string.IsNullOrWhiteSpace(existingId))
                {
                    return existingId;
                }
            }
        }

        var payload = new
        {
            name,
            cpfCnpj = string.IsNullOrWhiteSpace(cpf) ? null : cpf,
            email = string.IsNullOrWhiteSpace(email) ? null : email,
            mobilePhone = string.IsNullOrWhiteSpace(phone) ? null : phone
        };

        using var response = await SendJsonAsync(creds, HttpMethod.Post, "customers", payload, ct);
        response.EnsureSuccessStatusCode();

        var customer = await response.Content.ReadFromJsonAsync<AsaasCustomerResponse>(JsonOptions, ct)
            ?? throw new InvalidOperationException("Resposta inválida do Asaas ao criar cliente.");

        return customer.Id;
    }

    private async Task<ResolvedAsaasCredentials> ResolveCredentialsAsync(Guid academyId, CancellationToken ct)
    {
        if (configRepository is not null && secretProtector is not null)
        {
            var config = await configRepository.GetByAcademyIdIgnoreFiltersNoTrackingAsync(academyId, ct);
            if (config is not null && config.IsActive && !string.IsNullOrWhiteSpace(config.EncryptedApiKey))
            {
                var decrypted = secretProtector.Unprotect(config.EncryptedApiKey);
                var baseUrl = config.Environment == PaymentGatewayEnvironment.Production
                    ? ProductionBaseUrl
                    : SandboxBaseUrl;
                return new ResolvedAsaasCredentials(baseUrl, decrypted);
            }
        }

        return ResolveGlobalCredentials();
    }

    private ResolvedAsaasCredentials ResolveGlobalCredentials()
    {
        var baseUrl = string.IsNullOrWhiteSpace(_options.BaseUrl)
            ? SandboxBaseUrl
            : _options.BaseUrl.TrimEnd('/');
        return new ResolvedAsaasCredentials(baseUrl, _options.ApiKey);
    }

    private Task<HttpResponseMessage> SendJsonAsync(
        ResolvedAsaasCredentials creds,
        HttpMethod method,
        string relativePath,
        object payload,
        CancellationToken ct)
    {
        var req = CreateRequest(creds, method, relativePath);
        req.Content = JsonContent.Create(payload, options: JsonOptions);
        return httpClient.SendAsync(req, ct);
    }

    private Task<HttpResponseMessage> SendAsync(
        ResolvedAsaasCredentials creds,
        HttpMethod method,
        string relativePath,
        CancellationToken ct)
    {
        var req = CreateRequest(creds, method, relativePath);
        return httpClient.SendAsync(req, ct);
    }

    private static HttpRequestMessage CreateRequest(
        ResolvedAsaasCredentials creds,
        HttpMethod method,
        string relativePath)
    {
        var req = new HttpRequestMessage(method, $"{creds.BaseUrl.TrimEnd('/')}/{relativePath.TrimStart('/')}");
        if (!string.IsNullOrWhiteSpace(creds.ApiKey))
        {
            req.Headers.Add("access_token", creds.ApiKey);
        }

        return req;
    }

    private static string? MaskDocument(string? cpfCnpj)
    {
        if (string.IsNullOrWhiteSpace(cpfCnpj))
        {
            return null;
        }

        var digits = new string(cpfCnpj.Where(char.IsDigit).ToArray());
        if (digits.Length == 14)
        {
            return $"**.***.***/{digits[8..12]}-{digits[12..14]}";
        }

        if (digits.Length == 11)
        {
            return $"***.***.***-{digits[9..11]}";
        }

        return digits.Length >= 4 ? $"••••{digits[^4..]}" : "••••";
    }

    private static DateOnly ComputeNextDueDate(int dueDay)
    {
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var clampedDay = Math.Clamp(dueDay, 1, 28);
        if (clampedDay >= today.Day)
        {
            return new DateOnly(today.Year, today.Month, clampedDay);
        }

        var nextMonth = today.AddMonths(1);
        return new DateOnly(nextMonth.Year, nextMonth.Month, clampedDay);
    }

    private sealed record ResolvedAsaasCredentials(string BaseUrl, string ApiKey);

    private sealed record AsaasCustomerResponse(string Id);

    private sealed record AsaasCustomerListResponse(List<AsaasCustomerResponse>? Data);

    private sealed record AsaasPaymentResponse(
        string Id,
        string? BankSlipUrl,
        string? InvoiceUrl);

    private sealed record AsaasPaymentStatusResponse(
        string Id,
        string? Status,
        decimal? Value,
        DateTime? ConfirmedDate,
        DateTime? PaymentDate);

    private sealed record AsaasPixQrCodeResponse(
        string? EncodedImage,
        string? Payload);

    private sealed record AsaasIdentificationFieldResponse(
        string? IdentificationField);

    private sealed record AsaasSubscriptionResponse(
        string Id,
        string? InitialPaymentId = null);

    private sealed record AsaasCommercialInfoResponse(
        string? Name,
        string? CompanyName,
        string? TradingName,
        string? CpfCnpj);

    private sealed record AsaasWalletItem(string Id);

    private sealed record AsaasWalletListResponse(List<AsaasWalletItem>? Data);
}
