using System.Collections.Concurrent;
using DojoMaster.Services.Abstractions;
using Microsoft.Extensions.Logging;

namespace DojoMaster.Infrastructure.Email;

public sealed class FakeEmailSender(ILogger<FakeEmailSender> logger) : IEmailSender
{
    private readonly ConcurrentQueue<EmailMessage> _sentMessages = new();

    public IReadOnlyCollection<EmailMessage> SentMessages => _sentMessages.ToArray();

    public void Clear()
    {
        while (_sentMessages.TryDequeue(out _))
        {
        }
    }

    public Task SendAsync(EmailMessage message, CancellationToken ct = default)
    {
        _sentMessages.Enqueue(message);
        logger.LogInformation(
            "FakeEmailSender captured email to {Recipient} with subject {Subject}",
            message.ToEmail,
            message.Subject);
        return Task.CompletedTask;
    }
}
