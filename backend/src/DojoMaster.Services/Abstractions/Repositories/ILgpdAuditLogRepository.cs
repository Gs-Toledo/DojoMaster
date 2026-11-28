using DojoMaster.Domain.Entities;

namespace DojoMaster.Services.Abstractions.Repositories;

public interface ILgpdAuditLogRepository
{
    void Add(LgpdAuditLog log);
    void AddRange(params LgpdAuditLog[] logs);
}
