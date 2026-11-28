using DojoMaster.Domain.Entities;
using DojoMaster.Services.Abstractions.Repositories;
using Microsoft.EntityFrameworkCore;

namespace DojoMaster.Infrastructure.Persistence.Repositories;

public sealed class TeacherRepository(AppDbContext db) : ITeacherRepository
{
    public Task<List<Teacher>> ListWithDetailsOrderedNoTrackingAsync(CancellationToken ct = default) =>
        db.Teachers
            .AsNoTracking()
            .Include(t => t.User)
            .Include(t => t.TeacherModalities)
                .ThenInclude(tm => tm.Modality)
            .OrderBy(t => t.FullName)
            .ToListAsync(ct);

    public Task<Teacher?> GetByIdWithDetailsAsync(Guid id, CancellationToken ct = default) =>
        db.Teachers
            .Include(t => t.User)
            .Include(t => t.TeacherModalities)
            .FirstOrDefaultAsync(t => t.Id == id, ct);

    public Task<Guid?> GetTeacherIdByUserIdNoTrackingAsync(Guid userId, CancellationToken ct = default) =>
        db.Teachers
            .AsNoTracking()
            .Where(t => t.UserId == userId)
            .Select(t => (Guid?)t.Id)
            .FirstOrDefaultAsync(ct);

    public Task<List<Teacher>> GetByIdsAsync(IReadOnlyCollection<Guid> ids, CancellationToken ct = default) =>
        db.Teachers
            .Where(t => ids.Contains(t.Id))
            .ToListAsync(ct);

    public Task<int> CountByAcademyAndIdsIgnoreFiltersAsync(
        Guid academyId,
        IReadOnlyCollection<Guid> ids,
        CancellationToken ct = default) =>
        db.Teachers
            .IgnoreQueryFilters()
            .CountAsync(t => t.AcademyId == academyId && ids.Contains(t.Id), ct);

    public void Add(Teacher teacher) => db.Teachers.Add(teacher);

    public void RemoveTeacherModality(TeacherModality link) => db.TeacherModalities.Remove(link);
}
