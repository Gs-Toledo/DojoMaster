using System.Security.Cryptography;
using System.Text;
using DojoMaster.Domain.Entities;
using DojoMaster.Domain.Enums;
using DojoMaster.Services.Abstractions;
using DojoMaster.Services.Abstractions.Repositories;
using DojoMaster.Services.Common;
using DojoMaster.Services.DTOs;
using Microsoft.Extensions.Configuration;

namespace DojoMaster.Services.Services;

public interface IPaymentConfigService
{
    Task<ServiceResult<AcademyPaymentConfigDto>> GetMyPaymentConfigAsync(CancellationToken ct = default);

    Task<ServiceResult<TestPaymentConfigResponse>> TestConnectionAsync(
        TestPaymentConfigRequest request,
        CancellationToken ct = default);

    Task<ServiceResult<AcademyPaymentConfigDto>> UpsertMyPaymentConfigAsync(
        UpsertPaymentConfigRequest request,
        CancellationToken ct = default);

    Task<ServiceResult<RotateWebhookTokenResponse>> RotateWebhookTokenAsync(
        RotateWebhookTokenRequest request,
        CancellationToken ct = default);

    Task<bool> ValidateWebhookTokenForAcademyAsync(
        string academySlug,
        string? providedToken,
        CancellationToken ct = default);
}

public sealed class PaymentConfigService(
    ITenantContext tenantContext,
    IAcademyRepository academyRepository,
    IUserRepository userRepository,
    IAcademyPaymentConfigRepository configRepository,
    ISecretProtector secretProtector,
    IPaymentGateway paymentGateway,
    IConfiguration configuration,
    IUnitOfWork unitOfWork) : IPaymentConfigService
{
    public async Task<ServiceResult<AcademyPaymentConfigDto>> GetMyPaymentConfigAsync(
        CancellationToken ct = default)
    {
        if (tenantContext.AcademyId is not Guid academyId)
        {
            return ServiceResult<AcademyPaymentConfigDto>.Forbidden();
        }

        var academy = await academyRepository.GetByIdNoTrackingAsync(academyId, ct);
        if (academy is null)
        {
            return ServiceResult<AcademyPaymentConfigDto>.NotFound("ACADEMY_NOT_FOUND", "Academia não encontrada.");
        }

        var config = await configRepository.GetByAcademyIdAsync(academyId, ct);
        var auditLogs = await configRepository.ListRecentAuditLogsAsync(academyId, 20, ct);
        var hasGlobalKey = !string.IsNullOrWhiteSpace(configuration["Asaas:ApiKey"]);

        return ServiceResult<AcademyPaymentConfigDto>.Ok(
            ToDto(academy, config, auditLogs, hasGlobalKey, revealedWebhookToken: null));
    }

    public async Task<ServiceResult<TestPaymentConfigResponse>> TestConnectionAsync(
        TestPaymentConfigRequest request,
        CancellationToken ct = default)
    {
        if (tenantContext.AcademyId is not Guid academyId)
        {
            return ServiceResult<TestPaymentConfigResponse>.Forbidden();
        }

        if (!Enum.IsDefined(request.Environment))
        {
            return ServiceResult<TestPaymentConfigResponse>.BadRequest(
                "INVALID_REQUEST",
                "Ambiente de gateway inválido (use Sandbox ou Production).");
        }

        var rawApiKey = PasswordPolicy.Sanitize(request.ApiKey);
        var existingConfig = await configRepository.GetByAcademyIdAsync(academyId, ct);

        if (string.IsNullOrWhiteSpace(rawApiKey))
        {
            if (existingConfig is not null && !string.IsNullOrWhiteSpace(existingConfig.EncryptedApiKey))
            {
                rawApiKey = secretProtector.Unprotect(existingConfig.EncryptedApiKey);
            }
            else if (!string.IsNullOrWhiteSpace(configuration["Asaas:ApiKey"]))
            {
                rawApiKey = configuration["Asaas:ApiKey"]!.Trim();
            }
            else
            {
                return ServiceResult<TestPaymentConfigResponse>.BadRequest(
                    "PAYMENT_API_KEY_REQUIRED",
                    "Informe a chave de API do Asaas para testar a conexão.");
            }
        }

        var validation = await paymentGateway.ValidateCredentialsAsync(
            new GatewayCredentials(request.Environment, rawApiKey),
            ct);

        if (validation.IsValid && existingConfig is not null && string.IsNullOrWhiteSpace(request.ApiKey))
        {
            existingConfig.LastTestedAtUtc = DateTime.UtcNow;
            existingConfig.ConnectedAccountName = validation.AccountName ?? existingConfig.ConnectedAccountName;
            existingConfig.ConnectedAccountDocument = validation.MaskedDocument ?? existingConfig.ConnectedAccountDocument;
            existingConfig.ConnectedWalletId = validation.WalletId ?? existingConfig.ConnectedWalletId;
            await unitOfWork.SaveChangesAsync(ct);
        }

        return ServiceResult<TestPaymentConfigResponse>.Ok(
            new TestPaymentConfigResponse(
                validation.IsValid,
                validation.AccountName,
                validation.MaskedDocument,
                validation.WalletId,
                validation.ErrorMessage));
    }

    public async Task<ServiceResult<AcademyPaymentConfigDto>> UpsertMyPaymentConfigAsync(
        UpsertPaymentConfigRequest request,
        CancellationToken ct = default)
    {
        if (tenantContext.AcademyId is not Guid academyId || tenantContext.UserId is not Guid userId)
        {
            return ServiceResult<AcademyPaymentConfigDto>.Forbidden();
        }

        if (!Enum.IsDefined(request.Environment))
        {
            return ServiceResult<AcademyPaymentConfigDto>.BadRequest(
                "INVALID_REQUEST",
                "Ambiente de gateway inválido (use Sandbox ou Production).");
        }

        var sanitizedPassword = PasswordPolicy.Sanitize(request.CurrentPassword);
        var adminUser = await userRepository.GetByIdAndAcademyAsync(userId, academyId, ct);
        if (adminUser is null
            || !adminUser.IsActive
            || string.IsNullOrEmpty(sanitizedPassword)
            || !BCrypt.Net.BCrypt.Verify(sanitizedPassword, adminUser.PasswordHash))
        {
            return ServiceResult<AcademyPaymentConfigDto>.BadRequest(
                "INVALID_CURRENT_PASSWORD",
                "A senha atual do administrador está incorreta.");
        }

        var sanitizedApiKey = PasswordPolicy.Sanitize(request.ApiKey);
        if (string.IsNullOrWhiteSpace(sanitizedApiKey) || sanitizedApiKey.Length < 10)
        {
            return ServiceResult<AcademyPaymentConfigDto>.BadRequest(
                "PAYMENT_API_KEY_REQUIRED",
                "Informe uma chave de API válida do Asaas.");
        }

        var academy = await academyRepository.GetByIdNoTrackingAsync(academyId, ct);
        if (academy is null)
        {
            return ServiceResult<AcademyPaymentConfigDto>.NotFound("ACADEMY_NOT_FOUND", "Academia não encontrada.");
        }

        var validation = await paymentGateway.ValidateCredentialsAsync(
            new GatewayCredentials(request.Environment, sanitizedApiKey),
            ct);

        if (!validation.IsValid)
        {
            return ServiceResult<AcademyPaymentConfigDto>.BadRequest(
                "INVALID_PAYMENT_GATEWAY_CREDENTIALS",
                validation.ErrorMessage ?? "Chave de API rejeitada pelo gateway Asaas. Verifique o ambiente (Sandbox/Produção) e a chave informada.");
        }

        var existing = await configRepository.GetByAcademyIdAsync(academyId, ct);
        var now = DateTime.UtcNow;
        var previousSummary = existing is null
            ? "Não configurado"
            : FormatAccountSummary(existing.Environment, existing.ConnectedAccountName, existing.ApiKeyLast4);

        var apiKeyLast4 = sanitizedApiKey.Length >= 4
            ? sanitizedApiKey[^4..]
            : sanitizedApiKey;
        var encryptedApiKey = secretProtector.Protect(sanitizedApiKey);

        string? revealedWebhookToken = null;
        if (existing is null)
        {
            revealedWebhookToken = GenerateWebhookToken();
            existing = new AcademyPaymentConfig
            {
                Id = Guid.NewGuid(),
                AcademyId = academyId,
                Provider = "Asaas",
                Environment = request.Environment,
                EncryptedApiKey = encryptedApiKey,
                ApiKeyLast4 = apiKeyLast4,
                EncryptedWebhookToken = secretProtector.Protect(revealedWebhookToken),
                WebhookTokenLast4 = revealedWebhookToken[^4..],
                ConnectedAccountName = validation.AccountName,
                ConnectedAccountDocument = validation.MaskedDocument,
                ConnectedWalletId = validation.WalletId,
                IsActive = true,
                LastTestedAtUtc = now,
                UpdatedAtUtc = now,
                UpdatedByUserId = userId
            };
            configRepository.Add(existing);
        }
        else
        {
            existing.Environment = request.Environment;
            existing.EncryptedApiKey = encryptedApiKey;
            existing.ApiKeyLast4 = apiKeyLast4;
            existing.ConnectedAccountName = validation.AccountName;
            existing.ConnectedAccountDocument = validation.MaskedDocument;
            existing.ConnectedWalletId = validation.WalletId;
            existing.IsActive = true;
            existing.LastTestedAtUtc = now;
            existing.UpdatedAtUtc = now;
            existing.UpdatedByUserId = userId;

            if (string.IsNullOrWhiteSpace(existing.EncryptedWebhookToken))
            {
                revealedWebhookToken = GenerateWebhookToken();
                existing.EncryptedWebhookToken = secretProtector.Protect(revealedWebhookToken);
                existing.WebhookTokenLast4 = revealedWebhookToken[^4..];
            }
        }

        var newSummary = FormatAccountSummary(existing.Environment, existing.ConnectedAccountName, existing.ApiKeyLast4);
        configRepository.AddAuditLog(new PaymentConfigAuditLog
        {
            Id = Guid.NewGuid(),
            AcademyId = academyId,
            ChangedByUserId = userId,
            Action = previousSummary == "Não configurado" ? "Configured" : "Updated",
            PreviousAccountSummary = previousSummary,
            NewAccountSummary = newSummary,
            CreatedAtUtc = now
        });

        await unitOfWork.SaveChangesAsync(ct);

        var auditLogs = await configRepository.ListRecentAuditLogsAsync(academyId, 20, ct);
        var hasGlobalKey = !string.IsNullOrWhiteSpace(configuration["Asaas:ApiKey"]);
        return ServiceResult<AcademyPaymentConfigDto>.Ok(
            ToDto(academy, existing, auditLogs, hasGlobalKey, revealedWebhookToken));
    }

    public async Task<ServiceResult<RotateWebhookTokenResponse>> RotateWebhookTokenAsync(
        RotateWebhookTokenRequest request,
        CancellationToken ct = default)
    {
        if (tenantContext.AcademyId is not Guid academyId || tenantContext.UserId is not Guid userId)
        {
            return ServiceResult<RotateWebhookTokenResponse>.Forbidden();
        }

        var sanitizedPassword = PasswordPolicy.Sanitize(request.CurrentPassword);
        var adminUser = await userRepository.GetByIdAndAcademyAsync(userId, academyId, ct);
        if (adminUser is null
            || !adminUser.IsActive
            || string.IsNullOrEmpty(sanitizedPassword)
            || !BCrypt.Net.BCrypt.Verify(sanitizedPassword, adminUser.PasswordHash))
        {
            return ServiceResult<RotateWebhookTokenResponse>.BadRequest(
                "INVALID_CURRENT_PASSWORD",
                "A senha atual do administrador está incorreta.");
        }

        var config = await configRepository.GetByAcademyIdAsync(academyId, ct);
        if (config is null)
        {
            return ServiceResult<RotateWebhookTokenResponse>.BadRequest(
                "PAYMENT_CONFIG_NOT_FOUND",
                "Configure a chave de API do gateway antes de rotacionar o token do webhook.");
        }

        var academy = await academyRepository.GetByIdNoTrackingAsync(academyId, ct);
        if (academy is null)
        {
            return ServiceResult<RotateWebhookTokenResponse>.NotFound("ACADEMY_NOT_FOUND", "Academia não encontrada.");
        }

        var newToken = GenerateWebhookToken();
        var now = DateTime.UtcNow;

        config.EncryptedWebhookToken = secretProtector.Protect(newToken);
        config.WebhookTokenLast4 = newToken[^4..];
        config.UpdatedAtUtc = now;
        config.UpdatedByUserId = userId;

        configRepository.AddAuditLog(new PaymentConfigAuditLog
        {
            Id = Guid.NewGuid(),
            AcademyId = academyId,
            ChangedByUserId = userId,
            Action = "RotatedWebhookToken",
            PreviousAccountSummary = FormatAccountSummary(config.Environment, config.ConnectedAccountName, config.ApiKeyLast4),
            NewAccountSummary = $"Webhook rotacionado (••••{config.WebhookTokenLast4})",
            CreatedAtUtc = now
        });

        await unitOfWork.SaveChangesAsync(ct);

        return ServiceResult<RotateWebhookTokenResponse>.Ok(
            new RotateWebhookTokenResponse(
                BuildWebhookUrl(academy.Slug),
                newToken,
                $"••••{config.WebhookTokenLast4}"));
    }

    public async Task<bool> ValidateWebhookTokenForAcademyAsync(
        string academySlug,
        string? providedToken,
        CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(academySlug) || string.IsNullOrWhiteSpace(providedToken))
        {
            return false;
        }

        var normalizedSlug = academySlug.Trim().ToLowerInvariant();
        var config = await configRepository.GetByAcademySlugIgnoreFiltersNoTrackingAsync(normalizedSlug, ct);
        if (config is null || !config.IsActive || string.IsNullOrWhiteSpace(config.EncryptedWebhookToken))
        {
            return false;
        }

        string expectedToken;
        try
        {
            expectedToken = secretProtector.Unprotect(config.EncryptedWebhookToken);
        }
        catch
        {
            return false;
        }

        var providedBytes = Encoding.UTF8.GetBytes(providedToken.Trim());
        var expectedBytes = Encoding.UTF8.GetBytes(expectedToken.Trim());
        return providedBytes.Length == expectedBytes.Length
            && CryptographicOperations.FixedTimeEquals(providedBytes, expectedBytes);
    }

    private AcademyPaymentConfigDto ToDto(
        Academy academy,
        AcademyPaymentConfig? config,
        IReadOnlyList<PaymentConfigAuditLog> auditLogs,
        bool hasGlobalKey,
        string? revealedWebhookToken)
    {
        var auditDtos = auditLogs
            .Select(a => new PaymentConfigAuditLogDto(
                a.Id,
                a.ChangedByUserId,
                a.Action,
                a.PreviousAccountSummary,
                a.NewAccountSummary,
                a.CreatedAtUtc))
            .ToList();

        if (config is null)
        {
            var globalEnv = (configuration["Asaas:BaseUrl"] ?? string.Empty).Contains("sandbox", StringComparison.OrdinalIgnoreCase)
                ? PaymentGatewayEnvironment.Sandbox
                : PaymentGatewayEnvironment.Production;

            return new AcademyPaymentConfigDto(
                IsConfigured: hasGlobalKey,
                UsingGlobalFallback: hasGlobalKey,
                Provider: "Asaas",
                Environment: globalEnv,
                ApiKeyMasked: hasGlobalKey ? "Configuração global do servidor" : null,
                ConnectedAccountName: null,
                ConnectedAccountDocument: null,
                ConnectedWalletId: null,
                IsActive: hasGlobalKey,
                WebhookUrl: BuildWebhookUrl(academy.Slug),
                WebhookTokenMasked: null,
                LastTestedAtUtc: null,
                UpdatedAtUtc: null,
                AuditLogs: auditDtos,
                RevealedWebhookToken: null);
        }

        return new AcademyPaymentConfigDto(
            IsConfigured: true,
            UsingGlobalFallback: false,
            Provider: config.Provider,
            Environment: config.Environment,
            ApiKeyMasked: $"••••{config.ApiKeyLast4}",
            ConnectedAccountName: config.ConnectedAccountName,
            ConnectedAccountDocument: config.ConnectedAccountDocument,
            ConnectedWalletId: config.ConnectedWalletId,
            IsActive: config.IsActive,
            WebhookUrl: BuildWebhookUrl(academy.Slug),
            WebhookTokenMasked: string.IsNullOrWhiteSpace(config.WebhookTokenLast4)
                ? null
                : $"••••{config.WebhookTokenLast4}",
            LastTestedAtUtc: config.LastTestedAtUtc,
            UpdatedAtUtc: config.UpdatedAtUtc,
            AuditLogs: auditDtos,
            RevealedWebhookToken: revealedWebhookToken);
    }

    private string BuildWebhookUrl(string academySlug)
    {
        var publicApiBase = configuration["Api:PublicBaseUrl"]?.TrimEnd('/');
        if (!string.IsNullOrWhiteSpace(publicApiBase))
        {
            return $"{publicApiBase}/api/webhooks/asaas/{academySlug}";
        }

        return $"/api/webhooks/asaas/{academySlug}";
    }

    private static string FormatAccountSummary(
        PaymentGatewayEnvironment env,
        string? accountName,
        string last4) =>
        $"{env} — {(string.IsNullOrWhiteSpace(accountName) ? "Conta Asaas" : accountName)} (••••{last4})";

    private static string GenerateWebhookToken() =>
        $"whsec_{Convert.ToHexString(RandomNumberGenerator.GetBytes(24)).ToLowerInvariant()}";
}
