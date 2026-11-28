using DojoMaster.Domain.Entities;
using DojoMaster.Domain.Enums;

namespace DojoMaster.Services.Abstractions.Repositories;

public interface IStudentRepository
{
    Task<bool> ExistsByAcademyAndCpfIgnoreFiltersAsync(Guid academyId, string normalizedCpf, CancellationToken ct = default);
    Task<bool> ExistsNonAnonymizedByAcademyAndUserIdIgnoreFiltersAsync(Guid academyId, Guid userId, CancellationToken ct = default);
    Task<bool> HasOtherNonAnonymizedLinksIgnoreFiltersAsync(Guid userId, Guid excludeStudentId, CancellationToken ct = default);
    Task<List<Student>> ListWithDetailsOrderedNoTrackingAsync(CancellationToken ct = default);
    Task<Student?> GetByIdWithDetailsNoTrackingAsync(Guid id, CancellationToken ct = default);
    Task<Student?> GetByIdWithDetailsAsync(Guid id, CancellationToken ct = default);
    Task<Student?> GetByIdNoTrackingAsync(Guid id, CancellationToken ct = default);
    Task<StudentStatus?> GetStatusByIdNoTrackingAsync(Guid id, CancellationToken ct = default);
    Task<bool> IsTeacherAssignedAsync(Guid studentId, Guid teacherId, CancellationToken ct = default);
    Task<List<Student>> ListByUserOrGuardianWithDetailsNoTrackingAsync(Guid userId, CancellationToken ct = default);
    Task<List<Student>> ListFilteredWithDetailsNoTrackingAsync(
        Guid? teacherId,
        bool? hasComorbidity,
        bool? medicalCertPending,
        StudentStatus? status,
        CancellationToken ct = default);
    Task<Student?> GetByIdForPdfNoTrackingAsync(Guid id, CancellationToken ct = default);
    Task<string?> GetFullNameByUserIdNoTrackingAsync(Guid userId, CancellationToken ct = default);
    Task<Student?> GetByIdAndAcademyForAnonymizationIgnoreFiltersAsync(Guid academyId, Guid studentId, CancellationToken ct = default);
    Task<Student?> GetByIdAndAcademyForExportIgnoreFiltersAsync(Guid academyId, Guid studentId, CancellationToken ct = default);
    Task<List<(Guid StudentId, Guid AcademyId)>> ListExpiredInactiveIdsIgnoreFiltersAsync(DateTime utcNow, CancellationToken ct = default);
    Task<List<Student>> ListForDashboardNoTrackingAsync(CancellationToken ct = default);
    void Add(Student student);
    void RemoveStudentTeacher(StudentTeacher link);
    void RemoveParqForms(IEnumerable<ParqForm> forms);
}
