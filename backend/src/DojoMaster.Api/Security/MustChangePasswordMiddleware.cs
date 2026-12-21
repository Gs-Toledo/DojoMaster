using DojoMaster.Services.Common;

namespace DojoMaster.Api.Security;

public sealed class MustChangePasswordMiddleware(RequestDelegate next)
{
    private static readonly HashSet<string> AllowedPaths = new(StringComparer.OrdinalIgnoreCase)
    {
        "/api/auth/me",
        "/api/auth/change-initial-password",
        "/api/auth/refresh",
        "/api/auth/login",
        "/api/auth/forgot-password",
        "/api/auth/reset-password",
        "/health"
    };

    public async Task InvokeAsync(HttpContext context)
    {
        if (context.User.Identity?.IsAuthenticated == true
            && string.Equals(
                context.User.FindFirst("must_change_password")?.Value,
                "true",
                StringComparison.OrdinalIgnoreCase))
        {
            var path = context.Request.Path.Value ?? string.Empty;
            if (!AllowedPaths.Contains(path))
            {
                context.Response.StatusCode = StatusCodes.Status403Forbidden;
                context.Response.ContentType = "application/json";
                await context.Response.WriteAsJsonAsync(
                    new ApiError(
                        "PASSWORD_CHANGE_REQUIRED",
                        "É necessário alterar sua senha inicial antes de continuar."));
                return;
            }
        }

        await next(context);
    }
}
