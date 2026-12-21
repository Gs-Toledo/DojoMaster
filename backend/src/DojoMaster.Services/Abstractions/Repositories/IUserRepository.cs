using DojoMaster.Domain.Entities;

namespace DojoMaster.Services.Abstractions.Repositories;

public interface IUserRepository
{
    Task<User?> GetActiveByEmailNoTrackingAsync(Guid academyId, string normalizedEmail, CancellationToken ct = default);
    Task<User?> GetActiveByCpfNoTrackingAsync(Guid academyId, string cpfDigits, string rawIdentifier, CancellationToken ct = default);
    Task<User?> GetActiveByIdNoTrackingAsync(Guid id, Guid academyId, CancellationToken ct = default);
    Task<User?> GetByIdAndAcademyAsync(Guid id, Guid academyId, CancellationToken ct = default);
    Task<bool> ExistsByEmailAsync(Guid academyId, string normalizedEmail, CancellationToken ct = default);
    Task<bool> ExistsByCpfAsync(Guid academyId, string normalizedCpf, CancellationToken ct = default);
    Task<List<User>> FindByEmailOrCpfIgnoreFiltersAsync(Guid academyId, string? normalizedEmail, string? normalizedCpf, CancellationToken ct = default);
    Task<bool> AnyAdminExistsIgnoreFiltersAsync(CancellationToken ct = default);
    Task<bool> AnySuperAdminExistsIgnoreFiltersAsync(CancellationToken ct = default);
    Task<User?> GetActiveSuperAdminByEmailNoTrackingAsync(string normalizedEmail, CancellationToken ct = default);
    Task<User?> GetActiveSuperAdminByIdNoTrackingAsync(Guid id, CancellationToken ct = default);
    void Add(User user);
}
