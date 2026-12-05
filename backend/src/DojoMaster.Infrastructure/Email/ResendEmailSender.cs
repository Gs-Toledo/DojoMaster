using System.Net.Http.Headers;
using System.Net.Http.Json;
using DojoMaster.Services.Abstractions;
using Microsoft.Extensions.Options;

namespace DojoMaster.Infrastructure.Email;

public sealed class ResendEmailSender(
    HttpClient httpClient,
    IOptions<EmailOptions> options) : IEmailSender
{
    private readonly EmailOptions _options = options.Value;

    public async Task SendAsync(EmailMessage message, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(_options.ResendApiKey))
        {
            throw new InvalidOperationException("Email:ResendApiKey is not configured.");
        }

        var baseUrl = string.IsNullOrWhiteSpace(_options.ResendBaseUrl)
            ? "https://api.resend.com"
            : _options.ResendBaseUrl.TrimEnd('/');

        using var request = new HttpRequestMessage(HttpMethod.Post, $"{baseUrl}/emails");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _options.ResendApiKey);

        var fromHeader = string.IsNullOrWhiteSpace(_options.FromName)
            ? _options.FromAddress
            : $"{_options.FromName} <{_options.FromAddress}>";

        request.Content = JsonContent.Create(new
        {
            from = fromHeader,
            to = new[] { message.ToEmail },
            subject = message.Subject,
            text = message.TextBody,
            html = message.HtmlBody
        });

        using var response = await httpClient.SendAsync(request, ct);
        response.EnsureSuccessStatusCode();
    }
}
