namespace DojoMaster.Services.Abstractions;

public interface ITenantContext
{
    Guid? AcademyId { get; }
    Guid? UserId { get; }
    string? Role { get; }
}
