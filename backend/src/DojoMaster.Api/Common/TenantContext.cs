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
        TryParseGuidClaim("sub") ?? TryParseGuidClaim(ClaimTypes.NameIdentifier);

    public string? Role =>
        httpContextAccessor.HttpContext?.User.FindFirstValue("role")
        ?? httpContextAccessor.HttpContext?.User.FindFirstValue(ClaimTypes.Role);

    private Guid? TryParseGuidClaim(string claimType)
    {
        var raw = httpContextAccessor.HttpContext?.User.FindFirstValue(claimType);
        return Guid.TryParse(raw, out var value) ? value : null;
    }
}
