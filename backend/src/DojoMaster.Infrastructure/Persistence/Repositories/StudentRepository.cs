using DojoMaster.Domain.Entities;
using DojoMaster.Domain.Enums;
using DojoMaster.Services.Abstractions.Repositories;
using Microsoft.EntityFrameworkCore;

namespace DojoMaster.Infrastructure.Persistence.Repositories;

public sealed class StudentRepository(AppDbContext db) : IStudentRepository
{
    public Task<bool> ExistsByAcademyAndCpfIgnoreFiltersAsync(
        Guid academyId,
        string normalizedCpf,
        CancellationToken ct = default) =>
        db.Students
            .IgnoreQueryFilters()
            .AnyAsync(s => s.AcademyId == academyId && s.Cpf == normalizedCpf, ct);

    public Task<bool> ExistsNonAnonymizedByAcademyAndUserIdIgnoreFiltersAsync(
        Guid academyId,
        Guid userId,
        CancellationToken ct = default) =>
        db.Students
            .IgnoreQueryFilters()
            .AnyAsync(
                s => s.AcademyId == academyId
                    && s.UserId == userId
                    && s.Status != StudentStatus.Anonymized,
                ct);

    public Task<bool> HasOtherNonAnonymizedLinksIgnoreFiltersAsync(
        Guid userId,
        Guid excludeStudentId,
        CancellationToken ct = default) =>
        db.Students
            .IgnoreQueryFilters()
            .AnyAsync(
                s => s.Id != excludeStudentId
                    && s.Status != StudentStatus.Anonymized
                    && (s.UserId == userId || s.GuardianUserId == userId),
                ct);

    public Task<List<Student>> ListWithDetailsOrderedNoTrackingAsync(CancellationToken ct = default) =>
        IncludeStudentDetails(db.Students.AsNoTracking())
            .OrderBy(s => s.FullName)
            .ToListAsync(ct);

    public Task<Student?> GetByIdWithDetailsNoTrackingAsync(Guid id, CancellationToken ct = default) =>
        IncludeStudentDetails(db.Students.AsNoTracking())
            .FirstOrDefaultAsync(s => s.Id == id, ct);

    public Task<Student?> GetByIdWithDetailsAsync(Guid id, CancellationToken ct = default) =>
        IncludeStudentDetails(db.Students)
            .FirstOrDefaultAsync(s => s.Id == id, ct);

    public Task<Student?> GetByIdNoTrackingAsync(Guid id, CancellationToken ct = default) =>
        db.Students
            .AsNoTracking()
            .FirstOrDefaultAsync(s => s.Id == id, ct);

    public Task<StudentStatus?> GetStatusByIdNoTrackingAsync(Guid id, CancellationToken ct = default) =>
        db.Students
            .AsNoTracking()
            .Where(s => s.Id == id)
            .Select(s => (StudentStatus?)s.Status)
            .FirstOrDefaultAsync(ct);

    public Task<bool> IsTeacherAssignedAsync(Guid studentId, Guid teacherId, CancellationToken ct = default) =>
        db.StudentTeachers
            .AnyAsync(st => st.StudentId == studentId && st.TeacherId == teacherId, ct);

    public Task<List<Student>> ListByUserOrGuardianWithDetailsNoTrackingAsync(
        Guid userId,
        CancellationToken ct = default) =>
        IncludeStudentDetails(db.Students.AsNoTracking())
            .Where(s => s.UserId == userId || s.GuardianUserId == userId)
            .OrderBy(s => s.FullName)
            .ToListAsync(ct);

    public Task<List<Student>> ListFilteredWithDetailsNoTrackingAsync(
        Guid? teacherId,
        bool? hasComorbidity,
        bool? medicalCertPending,
        StudentStatus? status,
        CancellationToken ct = default)
    {
        IQueryable<Student> query = IncludeStudentDetails(db.Students.AsNoTracking());

        if (teacherId.HasValue)
        {
            var currentTeacherId = teacherId.Value;
            query = query.Where(s => s.StudentTeachers.Any(st => st.TeacherId == currentTeacherId));
        }

        if (hasComorbidity.HasValue)
        {
            query = hasComorbidity.Value
                ? query.Where(s => s.ComorbidityFlags.Any(c => c.IsActive))
                : query.Where(s => !s.ComorbidityFlags.Any(c => c.IsActive));
        }

        if (medicalCertPending.HasValue)
        {
            query = medicalCertPending.Value
                ? query.Where(s =>
                    s.MedicalCertificateStatus == MedicalCertificateStatus.PendingUpload
                    || s.MedicalCertificateStatus == MedicalCertificateStatus.PendingReview)
                : query.Where(s =>
                    s.MedicalCertificateStatus != MedicalCertificateStatus.PendingUpload
                    && s.MedicalCertificateStatus != MedicalCertificateStatus.PendingReview);
        }

        if (status.HasValue)
        {
            var filterStatus = status.Value;
            query = query.Where(s => s.Status == filterStatus);
        }

        return query
            .OrderBy(s => s.FullName)
            .ToListAsync(ct);
    }

    public Task<Student?> GetByIdForPdfNoTrackingAsync(Guid id, CancellationToken ct = default) =>
        db.Students
            .AsNoTracking()
            .AsSplitQuery()
            .Include(s => s.Academy)
            .Include(s => s.GuardianUser)
            .Include(s => s.StudentModalities)
                .ThenInclude(sm => sm.Modality)
            .Include(s => s.StudentTeachers)
            .Include(s => s.ParqForms)
            .FirstOrDefaultAsync(s => s.Id == id, ct);

    public Task<string?> GetFullNameByUserIdNoTrackingAsync(Guid userId, CancellationToken ct = default) =>
        db.Students
            .AsNoTracking()
            .Where(s => s.UserId == userId)
            .Select(s => s.FullName)
            .FirstOrDefaultAsync(ct);

    public Task<Student?> GetByIdAndAcademyForAnonymizationIgnoreFiltersAsync(
        Guid academyId,
        Guid studentId,
        CancellationToken ct = default) =>
        db.Students
            .IgnoreQueryFilters()
            .AsSplitQuery()
            .Include(s => s.ParqForms)
            .Include(s => s.ComorbidityFlags)
            .FirstOrDefaultAsync(s => s.Id == studentId && s.AcademyId == academyId, ct);

    public Task<Student?> GetByIdAndAcademyForExportIgnoreFiltersAsync(
        Guid academyId,
        Guid studentId,
        CancellationToken ct = default) =>
        db.Students
            .IgnoreQueryFilters()
            .AsNoTracking()
            .AsSplitQuery()
            .Include(s => s.Academy)
            .Include(s => s.StudentModalities)
                .ThenInclude(sm => sm.Modality)
            .Include(s => s.ParqForms)
            .Include(s => s.ComorbidityFlags)
            .FirstOrDefaultAsync(s => s.Id == studentId && s.AcademyId == academyId, ct);

    public async Task<List<(Guid StudentId, Guid AcademyId)>> ListExpiredInactiveIdsIgnoreFiltersAsync(
        DateTime utcNow,
        CancellationToken ct = default)
    {
        var rows = await db.Students
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Where(s =>
                s.Status == StudentStatus.Inactive
                && s.DataRetentionUntilUtc != null
                && s.DataRetentionUntilUtc <= utcNow)
            .Select(s => new { s.Id, s.AcademyId })
            .ToListAsync(ct);

        return rows.Select(r => (r.Id, r.AcademyId)).ToList();
    }

    public Task<List<Student>> ListForDashboardNoTrackingAsync(CancellationToken ct = default) =>
        db.Students
            .AsNoTracking()
            .AsSplitQuery()
            .Include(s => s.StudentModalities)
                .ThenInclude(sm => sm.Modality)
            .Include(s => s.ComorbidityFlags)
            .ToListAsync(ct);

    public void Add(Student student) => db.Students.Add(student);

    public void RemoveStudentTeacher(StudentTeacher link) => db.StudentTeachers.Remove(link);

    public void RemoveParqForms(IEnumerable<ParqForm> forms) => db.ParqForms.RemoveRange(forms);

    private static IQueryable<Student> IncludeStudentDetails(IQueryable<Student> query) =>
        query
            .AsSplitQuery()
            .Include(s => s.StudentModalities)
                .ThenInclude(sm => sm.Modality)
            .Include(s => s.StudentTeachers)
                .ThenInclude(st => st.Teacher)
            .Include(s => s.ParqForms)
            .Include(s => s.ComorbidityFlags);
}
