using DojoMaster.Domain.Entities;

namespace DojoMaster.Services.Abstractions.Repositories;

public interface IWebhookEventRepository
{
    Task<bool> ExistsAsync(string provider, string externalEventId, CancellationToken ct = default);
    void Add(WebhookEvent webhookEvent);
}
