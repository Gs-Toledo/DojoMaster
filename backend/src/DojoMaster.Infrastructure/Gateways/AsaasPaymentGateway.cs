using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using DojoMaster.Domain.Enums;
using DojoMaster.Services.Abstractions;
using Microsoft.Extensions.Options;

namespace DojoMaster.Infrastructure.Gateways;

public sealed class AsaasPaymentGateway(
    HttpClient httpClient,
    IOptions<AsaasOptions> options) : IPaymentGateway
{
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
        var customerId = await CreateCustomerAsync(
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

        using var paymentResponse = await SendJsonAsync(
            HttpMethod.Post,
            "payments",
            paymentPayload,
            ct);
        paymentResponse.EnsureSuccessStatusCode();

        var payment = await paymentResponse.Content.ReadFromJsonAsync<AsaasPaymentResponse>(JsonOptions, ct)
            ?? throw new InvalidOperationException("Resposta inválida do Asaas ao criar cobrança.");

        string? pixCopyPaste = null;
        using (var pixResponse = await SendAsync(HttpMethod.Get, $"payments/{payment.Id}/pixQrCode", ct))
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
            using var idFieldResponse = await SendAsync(
                HttpMethod.Get,
                $"payments/{payment.Id}/identificationField",
                ct);
            if (idFieldResponse.IsSuccessStatusCode)
            {
                var idField = await idFieldResponse.Content.ReadFromJsonAsync<AsaasIdentificationFieldResponse>(
                    JsonOptions,
                    ct);
                boletoBarcode = idField?.IdentificationField;
            }
        }

        return new GatewayChargeResult(
            ExternalChargeId: payment.Id,
            BoletoUrl: payment.BankSlipUrl ?? payment.InvoiceUrl,
            BoletoBarcode: boletoBarcode,
            PixCopyPaste: pixCopyPaste);
    }

    public async Task<GatewaySubscriptionResult> CreateRecurringCardSubscriptionAsync(
        GatewaySubscriptionRequest request,
        CancellationToken ct = default)
    {
        var customerId = await CreateCustomerAsync(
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

        using var response = await SendJsonAsync(
            HttpMethod.Post,
            "subscriptions",
            subscriptionPayload,
            ct);
        response.EnsureSuccessStatusCode();

        var created = await response.Content.ReadFromJsonAsync<AsaasSubscriptionResponse>(JsonOptions, ct)
            ?? throw new InvalidOperationException("Resposta inválida do Asaas ao criar assinatura.");

        return new GatewaySubscriptionResult(
            ExternalSubscriptionId: created.Id,
            InitialExternalChargeId: created.InitialPaymentId);
    }

    public async Task CancelChargeAsync(string externalChargeId, CancellationToken ct = default)
    {
        using var response = await SendAsync(
            HttpMethod.Delete,
            $"payments/{Uri.EscapeDataString(externalChargeId)}",
            ct);
        response.EnsureSuccessStatusCode();
    }

    public async Task CancelSubscriptionAsync(string externalSubscriptionId, CancellationToken ct = default)
    {
        using var response = await SendAsync(
            HttpMethod.Delete,
            $"subscriptions/{Uri.EscapeDataString(externalSubscriptionId)}",
            ct);
        response.EnsureSuccessStatusCode();
    }

    private async Task<string> CreateCustomerAsync(
        string name,
        string? cpf,
        string? email,
        string? phone,
        CancellationToken ct)
    {
        var payload = new
        {
            name,
            cpfCnpj = string.IsNullOrWhiteSpace(cpf) ? null : cpf,
            email = string.IsNullOrWhiteSpace(email) ? null : email,
            mobilePhone = string.IsNullOrWhiteSpace(phone) ? null : phone
        };

        using var response = await SendJsonAsync(HttpMethod.Post, "customers", payload, ct);
        response.EnsureSuccessStatusCode();

        var customer = await response.Content.ReadFromJsonAsync<AsaasCustomerResponse>(JsonOptions, ct)
            ?? throw new InvalidOperationException("Resposta inválida do Asaas ao criar cliente.");

        return customer.Id;
    }

    private Task<HttpResponseMessage> SendJsonAsync(
        HttpMethod method,
        string relativePath,
        object payload,
        CancellationToken ct)
    {
        var req = CreateRequest(method, relativePath);
        req.Content = JsonContent.Create(payload, options: JsonOptions);
        return httpClient.SendAsync(req, ct);
    }

    private Task<HttpResponseMessage> SendAsync(
        HttpMethod method,
        string relativePath,
        CancellationToken ct)
    {
        var req = CreateRequest(method, relativePath);
        return httpClient.SendAsync(req, ct);
    }

    private HttpRequestMessage CreateRequest(HttpMethod method, string relativePath)
    {
        var baseUrl = string.IsNullOrWhiteSpace(_options.BaseUrl)
            ? "https://sandbox.asaas.com/api/v3"
            : _options.BaseUrl.TrimEnd('/');

        var req = new HttpRequestMessage(method, $"{baseUrl}/{relativePath.TrimStart('/')}");
        if (!string.IsNullOrWhiteSpace(_options.ApiKey))
        {
            req.Headers.Add("access_token", _options.ApiKey);
        }

        return req;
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

    private sealed record AsaasCustomerResponse(string Id);

    private sealed record AsaasPaymentResponse(
        string Id,
        string? BankSlipUrl,
        string? InvoiceUrl);

    private sealed record AsaasPixQrCodeResponse(
        string? EncodedImage,
        string? Payload);

    private sealed record AsaasIdentificationFieldResponse(
        string? IdentificationField);

    private sealed record AsaasSubscriptionResponse(
        string Id,
        string? InitialPaymentId = null);
}
