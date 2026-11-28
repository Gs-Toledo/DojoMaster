using DojoMaster.Services.Abstractions;

namespace DojoMaster.Infrastructure.Gateways;

public sealed class FakeWhatsAppClient : IWhatsAppClient
{
    private readonly object _lock = new();
    private readonly List<WhatsAppBillingMessage> _sentMessages = new();

    public IReadOnlyList<WhatsAppBillingMessage> SentMessages
    {
        get
        {
            lock (_lock)
            {
                return _sentMessages.ToList();
            }
        }
    }

    public void Clear()
    {
        lock (_lock)
        {
            _sentMessages.Clear();
        }
    }

    public Task<WhatsAppSendResult> SendBillingTemplateAsync(
        WhatsAppBillingMessage message,
        CancellationToken ct = default)
    {
        lock (_lock)
        {
            _sentMessages.Add(message);
        }

        return Task.FromResult(new WhatsAppSendResult(
            Success: true,
            ExternalMessageId: $"wamid.fake.{Guid.NewGuid():N}",
            ErrorMessage: null));
    }
}
