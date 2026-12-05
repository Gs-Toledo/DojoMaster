using System.Threading.RateLimiting;
using DojoMaster.Services.Common;
using Microsoft.AspNetCore.RateLimiting;

namespace DojoMaster.Api.Configuration;

public static class RateLimitingSetup
{
    public const string AuthLoginPolicy = "auth-login";
    public const string AuthResetPolicy = "auth-reset";
    public const string PublicEndpointsPolicy = "public-endpoints";

    public static IServiceCollection AddDojoMasterRateLimiting(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        var enabled = !string.Equals(
            configuration["RateLimiting:Enabled"],
            "false",
            StringComparison.OrdinalIgnoreCase);

        var loginPermitLimit = GetInt(configuration, "RateLimiting:AuthLogin:PermitLimit", 10);
        var loginWindowSeconds = GetInt(configuration, "RateLimiting:AuthLogin:WindowSeconds", 60);

        var resetPermitLimit = GetInt(configuration, "RateLimiting:AuthReset:PermitLimit", 5);
        var resetWindowSeconds = GetInt(configuration, "RateLimiting:AuthReset:WindowSeconds", 60);

        var publicPermitLimit = GetInt(configuration, "RateLimiting:Public:PermitLimit", 30);
        var publicWindowSeconds = GetInt(configuration, "RateLimiting:Public:WindowSeconds", 60);

        services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            options.OnRejected = async (context, cancellationToken) =>
            {
                if (context.Lease.TryGetMetadata(MetadataName.RetryAfter, out var retryAfter))
                {
                    context.HttpContext.Response.Headers.RetryAfter =
                        ((int)Math.Ceiling(retryAfter.TotalSeconds)).ToString();
                }

                context.HttpContext.Response.StatusCode = StatusCodes.Status429TooManyRequests;
                context.HttpContext.Response.ContentType = "application/json";
                await context.HttpContext.Response.WriteAsJsonAsync(
                    new ApiError(
                        "RATE_LIMIT_EXCEEDED",
                        "Muitas tentativas em sequência. Aguarde alguns instantes e tente novamente."),
                    cancellationToken);
            };

            options.AddPolicy(AuthLoginPolicy, httpContext =>
                BuildPartition(httpContext, AuthLoginPolicy, enabled, loginPermitLimit, loginWindowSeconds));

            options.AddPolicy(AuthResetPolicy, httpContext =>
                BuildPartition(httpContext, AuthResetPolicy, enabled, resetPermitLimit, resetWindowSeconds));

            options.AddPolicy(PublicEndpointsPolicy, httpContext =>
                BuildPartition(httpContext, PublicEndpointsPolicy, enabled, publicPermitLimit, publicWindowSeconds));
        });

        return services;
    }

    private static RateLimitPartition<string> BuildPartition(
        HttpContext context,
        string policyName,
        bool enabled,
        int permitLimit,
        int windowSeconds)
    {
        if (!enabled)
        {
            return RateLimitPartition.GetNoLimiter("disabled");
        }

        var ip = context.Connection.RemoteIpAddress?.ToString() ?? "unknown";
        var key = $"{policyName}:{ip}";

        return RateLimitPartition.GetFixedWindowLimiter(
            key,
            _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = permitLimit,
                Window = TimeSpan.FromSeconds(windowSeconds),
                QueueLimit = 0,
                AutoReplenishment = true
            });
    }

    private static int GetInt(IConfiguration configuration, string key, int fallback) =>
        int.TryParse(configuration[key], out var parsed) && parsed > 0 ? parsed : fallback;
}
