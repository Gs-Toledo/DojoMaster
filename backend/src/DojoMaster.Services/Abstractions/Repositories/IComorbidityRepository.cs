using DojoMaster.Domain.Entities;

namespace DojoMaster.Services.Abstractions.Repositories;

public interface IComorbidityRepository
{
    Task<ComorbidityFlag?> GetByIdAndStudentIdAsync(Guid flagId, Guid studentId, CancellationToken ct = default);
    void Add(ComorbidityFlag flag);
    void Remove(ComorbidityFlag flag);
    void RemoveRange(IEnumerable<ComorbidityFlag> flags);
}
