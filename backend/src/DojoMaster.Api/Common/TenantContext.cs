using System.Security.Claims;

namespace DojoMaster.Api.Common;

public interface ITenantContext
{
    Guid? AcademyId { get; }
    Guid? UserId { get; }
    string? Role { get; }
}

public sealed class HttpTenantContext(IHttpContextAccessor httpContextAccessor) : ITenantContext
{
    public Guid? AcademyId => TryParseGuidClaim("academy_id");

    public Guid? UserId =>
        TryParseGuidClaim(ClaimTypes.NameIdentifier) ?? TryParseGuidClaim("sub");

    public string? Role =>
        httpContextAccessor.HttpContext?.User.FindFirstValue(ClaimTypes.Role)
        ?? httpContextAccessor.HttpContext?.User.FindFirstValue("role");

    private Guid? TryParseGuidClaim(string claimType)
    {
        var raw = httpContextAccessor.HttpContext?.User.FindFirstValue(claimType);
        return Guid.TryParse(raw, out var value) ? value : null;
    }
}
