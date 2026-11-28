using DojoMaster.Domain.Entities;
using DojoMaster.Services.Abstractions.Repositories;
using Microsoft.EntityFrameworkCore;

namespace DojoMaster.Infrastructure.Persistence.Repositories;

public sealed class ComorbidityRepository(AppDbContext db) : IComorbidityRepository
{
    public Task<ComorbidityFlag?> GetByIdAndStudentIdAsync(
        Guid flagId,
        Guid studentId,
        CancellationToken ct = default) =>
        db.ComorbidityFlags
            .FirstOrDefaultAsync(c => c.Id == flagId && c.StudentId == studentId, ct);

    public void Add(ComorbidityFlag flag) => db.ComorbidityFlags.Add(flag);

    public void Remove(ComorbidityFlag flag) => db.ComorbidityFlags.Remove(flag);

    public void RemoveRange(IEnumerable<ComorbidityFlag> flags) => db.ComorbidityFlags.RemoveRange(flags);
}
