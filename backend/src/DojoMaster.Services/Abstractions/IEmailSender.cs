namespace DojoMaster.Services.Abstractions;

public sealed record EmailMessage(
    string ToEmail,
    string Subject,
    string TextBody,
    string? HtmlBody = null);

public interface IEmailSender
{
    Task SendAsync(EmailMessage message, CancellationToken ct = default);
}
