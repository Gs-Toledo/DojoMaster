using DojoMaster.Domain.Entities;
using DojoMaster.Services.Abstractions.Repositories;
using Microsoft.EntityFrameworkCore;

namespace DojoMaster.Infrastructure.Persistence.Repositories;

public sealed class UserRepository(AppDbContext db) : IUserRepository
{
    public Task<User?> GetActiveByEmailNoTrackingAsync(
        Guid academyId,
        string normalizedEmail,
        CancellationToken ct = default) =>
        db.Users
            .AsNoTracking()
            .FirstOrDefaultAsync(
                u => u.AcademyId == academyId
                    && u.IsActive
                    && u.Email.ToLower() == normalizedEmail,
                ct);

    public Task<User?> GetActiveByCpfNoTrackingAsync(
        Guid academyId,
        string cpfDigits,
        string rawIdentifier,
        CancellationToken ct = default) =>
        db.Users
            .AsNoTracking()
            .FirstOrDefaultAsync(
                u => u.AcademyId == academyId
                    && u.IsActive
                    && (u.Cpf == cpfDigits || u.Cpf == rawIdentifier),
                ct);

    public Task<User?> GetActiveByIdNoTrackingAsync(
        Guid id,
        Guid academyId,
        CancellationToken ct = default) =>
        db.Users
            .AsNoTracking()
            .FirstOrDefaultAsync(
                u => u.Id == id && u.AcademyId == academyId && u.IsActive,
                ct);

    public Task<User?> GetByIdAndAcademyAsync(
        Guid id,
        Guid academyId,
        CancellationToken ct = default) =>
        db.Users
            .FirstOrDefaultAsync(
                u => u.Id == id && u.AcademyId == academyId,
                ct);

    public Task<bool> ExistsByEmailAsync(
        Guid academyId,
        string normalizedEmail,
        CancellationToken ct = default) =>
        db.Users
            .AnyAsync(
                u => u.AcademyId == academyId && u.Email.ToLower() == normalizedEmail,
                ct);

    public Task<bool> ExistsByCpfAsync(
        Guid academyId,
        string normalizedCpf,
        CancellationToken ct = default) =>
        db.Users
            .AnyAsync(
                u => u.AcademyId == academyId && u.Cpf == normalizedCpf,
                ct);

    public Task<List<User>> FindByEmailOrCpfIgnoreFiltersAsync(
        Guid academyId,
        string? normalizedEmail,
        string? normalizedCpf,
        CancellationToken ct = default)
    {
        if (normalizedEmail is not null && normalizedCpf is not null)
        {
            return db.Users
                .IgnoreQueryFilters()
                .Where(u => u.AcademyId == academyId && (u.Email == normalizedEmail || u.Cpf == normalizedCpf))
                .ToListAsync(ct);
        }

        if (normalizedEmail is not null)
        {
            return db.Users
                .IgnoreQueryFilters()
                .Where(u => u.AcademyId == academyId && u.Email == normalizedEmail)
                .ToListAsync(ct);
        }

        if (normalizedCpf is not null)
        {
            return db.Users
                .IgnoreQueryFilters()
                .Where(u => u.AcademyId == academyId && u.Cpf == normalizedCpf)
                .ToListAsync(ct);
        }

        return Task.FromResult(new List<User>());
    }

    public Task<bool> AnyAdminExistsIgnoreFiltersAsync(CancellationToken ct = default) =>
        db.Users
            .IgnoreQueryFilters()
            .AnyAsync(u => u.Role == DojoMaster.Domain.Enums.UserRole.Admin, ct);

    public Task<bool> AnySuperAdminExistsIgnoreFiltersAsync(CancellationToken ct = default) =>
        db.Users
            .IgnoreQueryFilters()
            .AnyAsync(u => u.Role == DojoMaster.Domain.Enums.UserRole.SuperAdmin, ct);

    public Task<User?> GetActiveSuperAdminByEmailNoTrackingAsync(
        string normalizedEmail,
        CancellationToken ct = default) =>
        db.Users
            .IgnoreQueryFilters()
            .AsNoTracking()
            .FirstOrDefaultAsync(
                u => u.Role == DojoMaster.Domain.Enums.UserRole.SuperAdmin
                    && u.AcademyId == null
                    && u.IsActive
                    && u.Email.ToLower() == normalizedEmail,
                ct);

    public Task<User?> GetActiveSuperAdminByIdNoTrackingAsync(
        Guid id,
        CancellationToken ct = default) =>
        db.Users
            .IgnoreQueryFilters()
            .AsNoTracking()
            .FirstOrDefaultAsync(
                u => u.Id == id
                    && u.Role == DojoMaster.Domain.Enums.UserRole.SuperAdmin
                    && u.AcademyId == null
                    && u.IsActive,
                ct);

    public void Add(User user) => db.Users.Add(user);
}
