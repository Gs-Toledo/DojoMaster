using DojoMaster.Domain.Entities;
using DojoMaster.Services.Abstractions.Repositories;
using Microsoft.EntityFrameworkCore;

namespace DojoMaster.Infrastructure.Persistence.Repositories;

public sealed class NotificationRuleRepository(AppDbContext db) : INotificationRuleRepository
{
    public Task<List<BillingNotificationRule>> ListByAcademyAsync(CancellationToken ct = default) =>
        db.BillingNotificationRules
            .AsNoTracking()
            .OrderBy(r => r.DaysOffset)
            .ToListAsync(ct);

    public Task<List<BillingNotificationRule>> ListActiveAllAcademiesIgnoreFiltersAsync(CancellationToken ct = default) =>
        db.BillingNotificationRules
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Where(r => r.IsActive)
            .OrderBy(r => r.AcademyId)
            .ThenBy(r => r.DaysOffset)
            .ToListAsync(ct);

    public async Task UpsertRulesAsync(
        Guid academyId,
        IReadOnlyList<BillingNotificationRule> rules,
        CancellationToken ct = default)
    {
        var existing = await db.BillingNotificationRules
            .Where(r => r.AcademyId == academyId)
            .ToListAsync(ct);

        var existingByTrigger = existing.ToDictionary(r => r.TriggerType);

        foreach (var incoming in rules)
        {
            if (existingByTrigger.TryGetValue(incoming.TriggerType, out var current))
            {
                current.DaysOffset = incoming.DaysOffset;
                current.TemplateName = incoming.TemplateName;
                current.MessageTemplate = incoming.MessageTemplate;
                current.IsActive = incoming.IsActive;
            }
            else
            {
                incoming.AcademyId = academyId;
                db.BillingNotificationRules.Add(incoming);
            }
        }
    }
}
