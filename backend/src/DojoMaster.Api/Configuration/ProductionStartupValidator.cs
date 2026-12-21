using Microsoft.Extensions.Configuration;

namespace DojoMaster.Api.Configuration;

public static class ProductionStartupValidator
{
    public static IReadOnlyList<string> CollectProductionErrors(IConfiguration configuration)
    {
        var errors = new List<string>();

        var jwtKey = configuration["Jwt:Key"] ?? string.Empty;
        if (string.IsNullOrWhiteSpace(jwtKey)
            || jwtKey.Length < 32
            || jwtKey.Contains("Change-In-Prod", StringComparison.OrdinalIgnoreCase)
            || jwtKey.Contains("Dev-Super-Secret", StringComparison.OrdinalIgnoreCase))
        {
            errors.Add("Jwt:Key must be a strong secret of at least 32 characters without development defaults.");
        }

        var encryptionKey = configuration["Security:EncryptionKey"] ?? string.Empty;
        if (string.IsNullOrWhiteSpace(encryptionKey) || encryptionKey.Length < 32)
        {
            errors.Add("Security:EncryptionKey must be configured with at least 32 characters in Production to encrypt tenant gateway credentials.");
        }

        var connStr = configuration.GetConnectionString("DefaultConnection") ?? string.Empty;
        if (string.IsNullOrWhiteSpace(connStr)
            || (connStr.Contains("Host=localhost", StringComparison.OrdinalIgnoreCase)
                && connStr.Contains("Password=dojomaster", StringComparison.OrdinalIgnoreCase)))
        {
            errors.Add("ConnectionStrings:DefaultConnection must point to a production PostgreSQL instance.");
        }

        var asaasApiKey = configuration["Asaas:ApiKey"] ?? string.Empty;
        var asaasWebhookToken = configuration["Asaas:WebhookAccessToken"] ?? string.Empty;
        if (string.IsNullOrWhiteSpace(asaasApiKey))
        {
            errors.Add("Asaas:ApiKey is required in Production (fail-closed).");
        }
        if (string.IsNullOrWhiteSpace(asaasWebhookToken)
            || string.Equals(asaasWebhookToken, "dev-asaas-webhook-token", StringComparison.OrdinalIgnoreCase))
        {
            errors.Add("Asaas:WebhookAccessToken must be set to a production secret.");
        }

        var whatsAppToken = configuration["WhatsApp:AccessToken"] ?? string.Empty;
        var whatsAppPhoneId = configuration["WhatsApp:PhoneNumberId"] ?? string.Empty;
        var whatsAppAppSecret = configuration["WhatsApp:AppSecret"] ?? string.Empty;
        var whatsAppVerifyToken = configuration["WhatsApp:WebhookVerifyToken"] ?? string.Empty;
        if (string.IsNullOrWhiteSpace(whatsAppToken) || string.IsNullOrWhiteSpace(whatsAppPhoneId))
        {
            errors.Add("WhatsApp:AccessToken and WhatsApp:PhoneNumberId are required in Production.");
        }
        if (string.IsNullOrWhiteSpace(whatsAppAppSecret))
        {
            errors.Add("WhatsApp:AppSecret is required in Production to validate webhook HMAC signatures.");
        }
        if (string.IsNullOrWhiteSpace(whatsAppVerifyToken)
            || string.Equals(whatsAppVerifyToken, "dev-whatsapp-verify-token", StringComparison.OrdinalIgnoreCase))
        {
            errors.Add("WhatsApp:WebhookVerifyToken must be set to a production secret.");
        }

        var storageProvider = configuration["Storage:Provider"] ?? "Local";
        if (!string.Equals(storageProvider, "S3", StringComparison.OrdinalIgnoreCase))
        {
            errors.Add("Storage:Provider must be 'S3' (AWS S3 or Cloudflare R2) in Production.");
        }
        else
        {
            if (string.IsNullOrWhiteSpace(configuration["Storage:S3:BucketName"])
                || string.IsNullOrWhiteSpace(configuration["Storage:S3:AccessKeyId"])
                || string.IsNullOrWhiteSpace(configuration["Storage:S3:SecretAccessKey"]))
            {
                errors.Add("Storage:S3:BucketName, AccessKeyId, and SecretAccessKey are required when Storage:Provider is S3.");
            }
        }

        var emailProvider = configuration["Email:Provider"] ?? "Fake";
        if (string.Equals(emailProvider, "Fake", StringComparison.OrdinalIgnoreCase)
            || string.IsNullOrWhiteSpace(emailProvider))
        {
            errors.Add("Email:Provider must be 'Resend' or 'Smtp' in Production.");
        }
        else if (string.Equals(emailProvider, "Resend", StringComparison.OrdinalIgnoreCase)
                 && string.IsNullOrWhiteSpace(configuration["Email:ResendApiKey"]))
        {
            errors.Add("Email:ResendApiKey is required when Email:Provider is Resend.");
        }
        else if (string.Equals(emailProvider, "Smtp", StringComparison.OrdinalIgnoreCase)
                 && string.IsNullOrWhiteSpace(configuration["Email:SmtpHost"]))
        {
            errors.Add("Email:SmtpHost is required when Email:Provider is Smtp.");
        }

        var allowedOrigins = configuration.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? [];
        if (allowedOrigins.Length == 0 || allowedOrigins.Any(o => string.IsNullOrWhiteSpace(o) || o.Trim() == "*"))
        {
            errors.Add("Cors:AllowedOrigins must contain explicit production origins (wildcard '*' is forbidden).");
        }

        return errors;
    }

    public static void ValidateOrThrow(IConfiguration configuration, bool isProduction)
    {
        if (!isProduction)
        {
            return;
        }

        var errors = CollectProductionErrors(configuration);
        if (errors.Count > 0)
        {
            throw new InvalidOperationException(
                "Production startup aborted (fail-closed configuration check failed):\n - "
                + string.Join("\n - ", errors));
        }
    }
}
