namespace DojoMaster.Infrastructure.Email;

public sealed class EmailOptions
{
    public const string SectionName = "Email";

    public string Provider { get; set; } = "Fake";
    public string FromAddress { get; set; } = "no-reply@dojomaster.local";
    public string FromName { get; set; } = "DojoMaster";
    public string PublicWebBaseUrl { get; set; } = "http://localhost:3000";

    // Resend
    public string ResendApiKey { get; set; } = string.Empty;
    public string ResendBaseUrl { get; set; } = "https://api.resend.com";

    // SMTP
    public string SmtpHost { get; set; } = string.Empty;
    public int SmtpPort { get; set; } = 587;
    public string SmtpUsername { get; set; } = string.Empty;
    public string SmtpPassword { get; set; } = string.Empty;
    public bool SmtpEnableSsl { get; set; } = true;
}
