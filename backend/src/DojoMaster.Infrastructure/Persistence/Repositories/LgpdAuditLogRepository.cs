using DojoMaster.Domain.Entities;
using DojoMaster.Services.Abstractions.Repositories;

namespace DojoMaster.Infrastructure.Persistence.Repositories;

public sealed class LgpdAuditLogRepository(AppDbContext db) : ILgpdAuditLogRepository
{
    public void Add(LgpdAuditLog log) => db.LgpdAuditLogs.Add(log);

    public void AddRange(params LgpdAuditLog[] logs) => db.LgpdAuditLogs.AddRange(logs);
}
