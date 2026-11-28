using DojoMaster.Domain.Entities;
using DojoMaster.Services.Abstractions.Repositories;
using Microsoft.EntityFrameworkCore;

namespace DojoMaster.Infrastructure.Persistence.Repositories;

public sealed class WebhookEventRepository(AppDbContext db) : IWebhookEventRepository
{
    public Task<bool> ExistsAsync(string provider, string externalEventId, CancellationToken ct = default) =>
        db.WebhookEvents.AnyAsync(
            e => e.Provider == provider && e.ExternalEventId == externalEventId,
            ct);

    public void Add(WebhookEvent webhookEvent) => db.WebhookEvents.Add(webhookEvent);
}
