using DojoMaster.Api.Common;
using DojoMaster.Api.Data;
using DojoMaster.Api.Data.Entities;
using Microsoft.EntityFrameworkCore;

namespace DojoMaster.Api.Features.Auth;

public sealed record LoginRequest(string AcademySlug, string Identifier, string Password);

public sealed record RefreshRequest(string RefreshToken);

public static class AuthEndpoints
{
    public static IEndpointRouteBuilder MapAuthEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapPost("/api/auth/login", async (
            LoginRequest request,
            AppDbContext db,
            IJwtTokenService tokenService,
            CancellationToken cancellationToken) =>
        {
            var normalizedSlug = request.AcademySlug?.Trim().ToLowerInvariant();
            var normalizedIdentifier = request.Identifier?.Trim();

            if (string.IsNullOrWhiteSpace(normalizedSlug)
                || string.IsNullOrWhiteSpace(normalizedIdentifier)
                || string.IsNullOrEmpty(request.Password))
            {
                return Results.Json(
                    new ApiError("INVALID_CREDENTIALS", "Credenciais inválidas."),
                    statusCode: StatusCodes.Status401Unauthorized);
            }

            var academy = await db.Academies
                .AsNoTracking()
                .FirstOrDefaultAsync(a => a.Slug == normalizedSlug, cancellationToken);

            if (academy is null)
            {
                return Results.Json(
                    new ApiError("INVALID_CREDENTIALS", "Credenciais inválidas."),
                    statusCode: StatusCodes.Status401Unauthorized);
            }

            User? user;
            if (normalizedIdentifier.Contains('@'))
            {
                var emailLower = normalizedIdentifier.ToLowerInvariant();
                user = await db.Users
                    .AsNoTracking()
                    .FirstOrDefaultAsync(
                        u => u.AcademyId == academy.Id
                            && u.IsActive
                            && u.Email.ToLower() == emailLower,
                        cancellationToken);
            }
            else
            {
                var cpfDigits = new string(normalizedIdentifier.Where(char.IsDigit).ToArray());
                user = cpfDigits.Length == 11
                    ? await db.Users
                        .AsNoTracking()
                        .FirstOrDefaultAsync(
                            u => u.AcademyId == academy.Id
                                && u.IsActive
                                && (u.Cpf == cpfDigits || u.Cpf == normalizedIdentifier),
                            cancellationToken)
                    : null;
            }

            if (user is null || !BCrypt.Net.BCrypt.Verify(request.Password, user.PasswordHash))
            {
                return Results.Json(
                    new ApiError("INVALID_CREDENTIALS", "Credenciais inválidas."),
                    statusCode: StatusCodes.Status401Unauthorized);
            }

            var tokens = await tokenService.IssueTokensAsync(user, cancellationToken);
            return Results.Ok(tokens);
        })
        .WithName("AuthLogin");

        app.MapPost("/api/auth/refresh", async (
            RefreshRequest request,
            IJwtTokenService tokenService,
            CancellationToken cancellationToken) =>
        {
            var tokens = await tokenService.RefreshAsync(request.RefreshToken, cancellationToken);
            if (tokens is null)
            {
                return Results.Json(
                    new ApiError("INVALID_REFRESH_TOKEN", "Token de atualização inválido ou expirado."),
                    statusCode: StatusCodes.Status401Unauthorized);
            }

            return Results.Ok(tokens);
        })
        .WithName("AuthRefresh");

        app.MapGet("/api/auth/me", async (
            ITenantContext tenantContext,
            AppDbContext db,
            CancellationToken cancellationToken) =>
        {
            if (tenantContext.UserId is null || tenantContext.AcademyId is null)
            {
                return Results.Unauthorized();
            }

            var user = await db.Users
                .AsNoTracking()
                .Where(u => u.Id == tenantContext.UserId.Value
                    && u.AcademyId == tenantContext.AcademyId.Value
                    && u.IsActive)
                .Select(u => new CurrentUserDto(
                    u.Id,
                    u.AcademyId,
                    u.Email,
                    u.Cpf,
                    u.Role.ToString()))
                .FirstOrDefaultAsync(cancellationToken);

            if (user is null)
            {
                return Results.Unauthorized();
            }

            return Results.Ok(user);
        })
        .RequireAuthorization("Authenticated")
        .WithName("AuthMe");

        return app;
    }
}
