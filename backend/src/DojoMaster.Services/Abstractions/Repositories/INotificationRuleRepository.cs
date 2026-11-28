using DojoMaster.Domain.Entities;

namespace DojoMaster.Services.Abstractions.Repositories;

public interface INotificationRuleRepository
{
    Task<List<BillingNotificationRule>> ListByAcademyAsync(CancellationToken ct = default);
    Task<List<BillingNotificationRule>> ListActiveAllAcademiesIgnoreFiltersAsync(CancellationToken ct = default);
    Task UpsertRulesAsync(Guid academyId, IReadOnlyList<BillingNotificationRule> rules, CancellationToken ct = default);
}
