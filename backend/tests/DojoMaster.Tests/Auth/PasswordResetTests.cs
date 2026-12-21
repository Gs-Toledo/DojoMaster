using System.Net;
using System.Net.Http.Json;
using System.Text.RegularExpressions;
using DojoMaster.Domain.Entities;
using DojoMaster.Domain.Enums;
using DojoMaster.Infrastructure.Email;
using DojoMaster.Infrastructure.Persistence;
using DojoMaster.Services.Common;
using DojoMaster.Services.DTOs;
using DojoMaster.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace DojoMaster.Tests.Auth;

public sealed class PasswordResetTests : IClassFixture<ApiTestFactory>
{
    private readonly ApiTestFactory _factory;

    public PasswordResetTests(ApiTestFactory factory)
    {
        _factory = factory;
    }

    private async Task<(Academy Academy, User User)> SeedUserAsync(
        string slug,
        string email,
        string password,
        bool isActive = true)
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        var academy = new Academy
        {
            Id = Guid.NewGuid(),
            Name = $"Academia {slug}",
            Slug = slug,
            PrimaryColor = "#B91C1C",
            SecondaryColor = "#1E293B"
        };

        var user = new User
        {
            Id = Guid.NewGuid(),
            AcademyId = academy.Id,
            FullName = "Aluno Teste",
            Email = email,
            PasswordHash = BCrypt.Net.BCrypt.HashPassword(password),
            Role = UserRole.Member,
            IsActive = isActive
        };

        db.Academies.Add(academy);
        db.Users.Add(user);
        await db.SaveChangesAsync();

        return (academy, user);
    }

    private static string ExtractTokenFromEmail(string body)
    {
        var match = Regex.Match(body, @"token=([a-f0-9]+)", RegexOptions.IgnoreCase);
        Assert.True(match.Success, $"Reset token not found in email body: {body}");
        return match.Groups[1].Value;
    }

    [Fact]
    public async Task ForgotPassword_UnknownEmailOrAcademyOrInactiveUser_ReturnsGenericOkWithoutSendingEmail()
    {
        var fakeEmail = _factory.Services.GetRequiredService<FakeEmailSender>();
        fakeEmail.Clear();

        await SeedUserAsync("dojo-reset-inactive", "inactive@dojo.test", "OldPass123", isActive: false);

        using var client = _factory.CreateClient();

        var r1 = await client.PostAsJsonAsync(
            "/api/auth/forgot-password",
            new ForgotPasswordRequest("nonexistent-dojo", "nobody@dojo.test"));
        var r2 = await client.PostAsJsonAsync(
            "/api/auth/forgot-password",
            new ForgotPasswordRequest("dojo-reset-inactive", "missing@dojo.test"));
        var r3 = await client.PostAsJsonAsync(
            "/api/auth/forgot-password",
            new ForgotPasswordRequest("dojo-reset-inactive", "inactive@dojo.test"));

        Assert.Equal(HttpStatusCode.OK, r1.StatusCode);
        Assert.Equal(HttpStatusCode.OK, r2.StatusCode);
        Assert.Equal(HttpStatusCode.OK, r3.StatusCode);

        var m1 = await r1.Content.ReadFromJsonAsync<MessageResponse>();
        var m2 = await r2.Content.ReadFromJsonAsync<MessageResponse>();
        var m3 = await r3.Content.ReadFromJsonAsync<MessageResponse>();
        Assert.Equal(m1!.Message, m2!.Message);
        Assert.Equal(m2.Message, m3!.Message);
        Assert.Empty(fakeEmail.SentMessages);
    }

    [Fact]
    public async Task ForgotAndResetPassword_ValidFlow_UpdatesPasswordRevokesRefreshTokensAndBlocksTokenReuse()
    {
        var fakeEmail = _factory.Services.GetRequiredService<FakeEmailSender>();
        fakeEmail.Clear();

        var (_, user) = await SeedUserAsync("dojo-reset-flow", "member@reset.test", "OldPass123");
        using var client = _factory.CreateClient();

        // Login first to obtain an active refresh token
        var loginResp = await client.PostAsJsonAsync(
            "/api/auth/login",
            new LoginRequest("dojo-reset-flow", "member@reset.test", "OldPass123"));
        Assert.Equal(HttpStatusCode.OK, loginResp.StatusCode);
        var initialTokens = await loginResp.Content.ReadFromJsonAsync<AuthTokenResponse>();
        Assert.NotNull(initialTokens);

        // Request reset twice: second token must invalidate the first
        var forgot1 = await client.PostAsJsonAsync(
            "/api/auth/forgot-password",
            new ForgotPasswordRequest("dojo-reset-flow", "MEMBER@RESET.TEST"));
        Assert.Equal(HttpStatusCode.OK, forgot1.StatusCode);

        var forgot2 = await client.PostAsJsonAsync(
            "/api/auth/forgot-password",
            new ForgotPasswordRequest("dojo-reset-flow", "member@reset.test"));
        Assert.Equal(HttpStatusCode.OK, forgot2.StatusCode);

        var emails = fakeEmail.SentMessages.Where(m => m.ToEmail == user.Email).ToList();
        Assert.Equal(2, emails.Count);

        var firstToken = ExtractTokenFromEmail(emails[0].TextBody);
        var secondToken = ExtractTokenFromEmail(emails[1].TextBody);
        Assert.NotEqual(firstToken, secondToken);

        // First token must already be invalidated
        var firstAttempt = await client.PostAsJsonAsync(
            "/api/auth/reset-password",
            new ResetPasswordRequest(firstToken, "NewStrongPass1"));
        Assert.Equal(HttpStatusCode.BadRequest, firstAttempt.StatusCode);
        var firstErr = await firstAttempt.Content.ReadFromJsonAsync<ApiError>();
        Assert.Equal("INVALID_OR_EXPIRED_RESET_TOKEN", firstErr!.ErrorCode);

        // Weak password rejected before consuming the valid token
        var weakAttempt = await client.PostAsJsonAsync(
            "/api/auth/reset-password",
            new ResetPasswordRequest(secondToken, "1234567"));
        Assert.Equal(HttpStatusCode.BadRequest, weakAttempt.StatusCode);
        var weakErr = await weakAttempt.Content.ReadFromJsonAsync<ApiError>();
        Assert.Equal("PASSWORD_POLICY_VIOLATION", weakErr!.ErrorCode);

        // Valid reset with second token succeeds
        var validReset = await client.PostAsJsonAsync(
            "/api/auth/reset-password",
            new ResetPasswordRequest(secondToken, "NewStrongPass9"));
        Assert.Equal(HttpStatusCode.OK, validReset.StatusCode);

        // Reusing the same token must fail
        var replayAttempt = await client.PostAsJsonAsync(
            "/api/auth/reset-password",
            new ResetPasswordRequest(secondToken, "AnotherPass99"));
        Assert.Equal(HttpStatusCode.BadRequest, replayAttempt.StatusCode);

        // Previous refresh token must have been revoked
        var refreshAttempt = await client.PostAsJsonAsync(
            "/api/auth/refresh",
            new RefreshRequest(initialTokens!.RefreshToken));
        Assert.Equal(HttpStatusCode.Unauthorized, refreshAttempt.StatusCode);

        // Old password no longer works; new password works
        var oldLogin = await client.PostAsJsonAsync(
            "/api/auth/login",
            new LoginRequest("dojo-reset-flow", "member@reset.test", "OldPass123"));
        Assert.Equal(HttpStatusCode.Unauthorized, oldLogin.StatusCode);

        var newLogin = await client.PostAsJsonAsync(
            "/api/auth/login",
            new LoginRequest("dojo-reset-flow", "member@reset.test", "NewStrongPass9"));
        Assert.Equal(HttpStatusCode.OK, newLogin.StatusCode);
    }

    [Fact]
    public async Task ResetPassword_ExpiredToken_ReturnsBadRequest()
    {
        var fakeEmail = _factory.Services.GetRequiredService<FakeEmailSender>();
        fakeEmail.Clear();

        var (_, user) = await SeedUserAsync("dojo-reset-expired", "expired@reset.test", "OldPass123");
        using var client = _factory.CreateClient();

        await client.PostAsJsonAsync(
            "/api/auth/forgot-password",
            new ForgotPasswordRequest("dojo-reset-expired", user.Email));

        var email = fakeEmail.SentMessages.Last(m => m.ToEmail == user.Email);
        var token = ExtractTokenFromEmail(email.TextBody);

        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var entity = await db.PasswordResetTokens
                .IgnoreQueryFilters()
                .FirstAsync(t => t.UserId == user.Id);
            entity.ExpiresAtUtc = DateTime.UtcNow.AddMinutes(-1);
            await db.SaveChangesAsync();
        }

        var response = await client.PostAsJsonAsync(
            "/api/auth/reset-password",
            new ResetPasswordRequest(token, "ValidNewPass1"));
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var error = await response.Content.ReadFromJsonAsync<ApiError>();
        Assert.Equal("INVALID_OR_EXPIRED_RESET_TOKEN", error!.ErrorCode);
    }
}
