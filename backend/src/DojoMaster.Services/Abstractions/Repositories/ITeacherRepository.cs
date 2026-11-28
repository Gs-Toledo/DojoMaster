using DojoMaster.Domain.Entities;

namespace DojoMaster.Services.Abstractions.Repositories;

public interface ITeacherRepository
{
    Task<List<Teacher>> ListWithDetailsOrderedNoTrackingAsync(CancellationToken ct = default);
    Task<Teacher?> GetByIdWithDetailsAsync(Guid id, CancellationToken ct = default);
    Task<Guid?> GetTeacherIdByUserIdNoTrackingAsync(Guid userId, CancellationToken ct = default);
    Task<List<Teacher>> GetByIdsAsync(IReadOnlyCollection<Guid> ids, CancellationToken ct = default);
    Task<int> CountByAcademyAndIdsIgnoreFiltersAsync(Guid academyId, IReadOnlyCollection<Guid> ids, CancellationToken ct = default);
    void Add(Teacher teacher);
    void RemoveTeacherModality(TeacherModality link);
}
