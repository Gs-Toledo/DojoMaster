using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using DojoMaster.Domain.Entities;
using DojoMaster.Domain.Enums;
using DojoMaster.Infrastructure.Persistence;
using DojoMaster.Services.Common;
using DojoMaster.Services.DTOs;
using DojoMaster.Tests.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace DojoMaster.Tests.Auth;

public sealed class AuthAndRbacTests : IClassFixture<ApiTestFactory>
{
    private readonly ApiTestFactory _factory;

    public AuthAndRbacTests(ApiTestFactory factory)
    {
        _factory = factory;
    }

    private async Task<(Academy Academy, User User)> SeedAcademyAndUserAsync(
        string slug,
        string email,
        string? cpf,
        string password,
        UserRole role)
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
            Email = email,
            Cpf = cpf,
            PasswordHash = BCrypt.Net.BCrypt.HashPassword(password),
            Role = role,
            IsActive = true
        };

        db.Academies.Add(academy);
        db.Users.Add(user);
        await db.SaveChangesAsync();

        return (academy, user);
    }

    [Fact]
    public async Task Login_WithEmailAndPassword_ReturnsJwtWithAcademyIdAndRoleClaims()
    {
        var (academy, user) = await SeedAcademyAndUserAsync(
            slug: "dojo-email-login",
            email: "admin@dojo.test",
            cpf: "11122233344",
            password: "StrongPassword!123",
            role: UserRole.Admin);

        using var client = _factory.CreateClient();
        var loginResponse = await client.PostAsJsonAsync(
            "/api/auth/login",
            new LoginRequest("dojo-email-login", "ADMIN@DOJO.TEST", "StrongPassword!123"));

        Assert.Equal(HttpStatusCode.OK, loginResponse.StatusCode);

        var tokens = await loginResponse.Content.ReadFromJsonAsync<AuthTokenResponse>();
        Assert.NotNull(tokens);
        Assert.False(string.IsNullOrWhiteSpace(tokens.AccessToken));
        Assert.False(string.IsNullOrWhiteSpace(tokens.RefreshToken));
        Assert.True(tokens.ExpiresAtUtc > DateTime.UtcNow);

        var jwt = new JwtSecurityTokenHandler().ReadJwtToken(tokens.AccessToken);
        Assert.Equal(academy.Id.ToString(), jwt.Claims.FirstOrDefault(c => c.Type == "academy_id")?.Value);
        Assert.Equal(user.Id.ToString(), jwt.Claims.FirstOrDefault(c => c.Type == "sub")?.Value);
        Assert.Equal("Admin", jwt.Claims.FirstOrDefault(c => c.Type == "role")?.Value);
        Assert.Equal("admin@dojo.test", jwt.Claims.FirstOrDefault(c => c.Type == "email")?.Value);

        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", tokens.AccessToken);
        var meResponse = await client.GetAsync("/api/auth/me");
        Assert.Equal(HttpStatusCode.OK, meResponse.StatusCode);

        var me = await meResponse.Content.ReadFromJsonAsync<CurrentUserDto>();
        Assert.NotNull(me);
        Assert.Equal(user.Id, me.Id);
        Assert.Equal(academy.Id, me.AcademyId);
        Assert.Equal("admin@dojo.test", me.Email);
        Assert.Equal("11122233344", me.Cpf);
        Assert.Equal("Admin", me.Role);
    }

    [Fact]
    public async Task Login_WithCpfAndPassword_ReturnsJwt()
    {
        var (academy, user) = await SeedAcademyAndUserAsync(
            slug: "dojo-cpf-login",
            email: "aluno@dojo.test",
            cpf: "12345678901",
            password: "CpfPassword!123",
            role: UserRole.Member);

        using var client = _factory.CreateClient();
        var loginResponse = await client.PostAsJsonAsync(
            "/api/auth/login",
            new LoginRequest("dojo-cpf-login", "123.456.789-01", "CpfPassword!123"));

        Assert.Equal(HttpStatusCode.OK, loginResponse.StatusCode);

        var tokens = await loginResponse.Content.ReadFromJsonAsync<AuthTokenResponse>();
        Assert.NotNull(tokens);
        Assert.False(string.IsNullOrWhiteSpace(tokens.AccessToken));

        var jwt = new JwtSecurityTokenHandler().ReadJwtToken(tokens.AccessToken);
        Assert.Equal(academy.Id.ToString(), jwt.Claims.FirstOrDefault(c => c.Type == "academy_id")?.Value);
        Assert.Equal(user.Id.ToString(), jwt.Claims.FirstOrDefault(c => c.Type == "sub")?.Value);
        Assert.Equal("Member", jwt.Claims.FirstOrDefault(c => c.Type == "role")?.Value);
    }

    [Fact]
    public async Task RefreshToken_RotatesToken_AndRejectsReusedToken()
    {
        await SeedAcademyAndUserAsync(
            slug: "dojo-refresh-test",
            email: "teacher@dojo.test",
            cpf: "55566677788",
            password: "RefreshPassword!123",
            role: UserRole.Teacher);

        using var client = _factory.CreateClient();
        var loginResponse = await client.PostAsJsonAsync(
            "/api/auth/login",
            new LoginRequest("dojo-refresh-test", "teacher@dojo.test", "RefreshPassword!123"));
        Assert.Equal(HttpStatusCode.OK, loginResponse.StatusCode);

        var initialTokens = await loginResponse.Content.ReadFromJsonAsync<AuthTokenResponse>();
        Assert.NotNull(initialTokens);

        var refreshResponse = await client.PostAsJsonAsync(
            "/api/auth/refresh",
            new RefreshRequest(initialTokens.RefreshToken));
        Assert.Equal(HttpStatusCode.OK, refreshResponse.StatusCode);

        var rotatedTokens = await refreshResponse.Content.ReadFromJsonAsync<AuthTokenResponse>();
        Assert.NotNull(rotatedTokens);
        Assert.NotEqual(initialTokens.RefreshToken, rotatedTokens.RefreshToken);
        Assert.False(string.IsNullOrWhiteSpace(rotatedTokens.AccessToken));

        var reuseResponse = await client.PostAsJsonAsync(
            "/api/auth/refresh",
            new RefreshRequest(initialTokens.RefreshToken));
        Assert.Equal(HttpStatusCode.Unauthorized, reuseResponse.StatusCode);

        var error = await reuseResponse.Content.ReadFromJsonAsync<ApiError>();
        Assert.NotNull(error);
        Assert.Equal("INVALID_REFRESH_TOKEN", error.ErrorCode);
    }

    [Fact]
    public async Task PutAcademyBranding_AsMember_Returns403Forbidden()
    {
        await SeedAcademyAndUserAsync(
            slug: "dojo-rbac-member",
            email: "member@dojo.test",
            cpf: "99988877766",
            password: "MemberPassword!123",
            role: UserRole.Member);

        using var client = _factory.CreateClient();
        var loginResponse = await client.PostAsJsonAsync(
            "/api/auth/login",
            new LoginRequest("dojo-rbac-member", "member@dojo.test", "MemberPassword!123"));
        var tokens = await loginResponse.Content.ReadFromJsonAsync<AuthTokenResponse>();
        Assert.NotNull(tokens);

        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", tokens.AccessToken);
        var putResponse = await client.PutAsJsonAsync(
            "/api/academies/me/branding",
            new UpdateBrandingRequest(
                Name: "Hacked Dojo",
                AddressDisplay: null,
                LogoUrl: null,
                IconUrl: null,
                WatermarkUrl: null,
                BannerUrl: null,
                PrimaryColor: "#000000",
                SecondaryColor: null));

        Assert.Equal(HttpStatusCode.Forbidden, putResponse.StatusCode);
    }

    [Fact]
    public async Task PutAcademyBranding_AsAdmin_UpdatesBrandingAndReturns200()
    {
        await SeedAcademyAndUserAsync(
            slug: "dojo-rbac-admin",
            email: "owner@dojo.test",
            cpf: "44433322211",
            password: "AdminPassword!123",
            role: UserRole.Admin);

        using var client = _factory.CreateClient();
        var loginResponse = await client.PostAsJsonAsync(
            "/api/auth/login",
            new LoginRequest("dojo-rbac-admin", "owner@dojo.test", "AdminPassword!123"));
        var tokens = await loginResponse.Content.ReadFromJsonAsync<AuthTokenResponse>();
        Assert.NotNull(tokens);

        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", tokens.AccessToken);
        var putResponse = await client.PutAsJsonAsync(
            "/api/academies/me/branding",
            new UpdateBrandingRequest(
                Name: "CT Updated JJ",
                AddressDisplay: "Av. Paulista, 1000",
                LogoUrl: "https://cdn.dojomaster.local/new-logo.png",
                IconUrl: null,
                WatermarkUrl: null,
                BannerUrl: null,
                PrimaryColor: "#0F766E",
                SecondaryColor: null));

        Assert.Equal(HttpStatusCode.OK, putResponse.StatusCode);

        var updated = await putResponse.Content.ReadFromJsonAsync<AcademyBrandingDto>();
        Assert.NotNull(updated);
        Assert.Equal("CT Updated JJ", updated.Name);
        Assert.Equal("#0F766E", updated.PrimaryColor);
        Assert.Equal("https://cdn.dojomaster.local/new-logo.png", updated.LogoUrl);

        var publicResponse = await client.GetAsync("/api/public/academies/dojo-rbac-admin/branding");
        Assert.Equal(HttpStatusCode.OK, publicResponse.StatusCode);

        var persisted = await publicResponse.Content.ReadFromJsonAsync<AcademyBrandingDto>();
        Assert.NotNull(persisted);
        Assert.Equal("CT Updated JJ", persisted.Name);
        Assert.Equal("#0F766E", persisted.PrimaryColor);
        Assert.Equal("https://cdn.dojomaster.local/new-logo.png", persisted.LogoUrl);
        Assert.Equal("Av. Paulista, 1000", persisted.AddressDisplay);
    }

    [Fact]
    public async Task Login_WithInvalidPassword_Returns401WithInvalidCredentials()
    {
        await SeedAcademyAndUserAsync(
            slug: "dojo-bad-password",
            email: "user@dojo.test",
            cpf: null,
            password: "CorrectPassword!123",
            role: UserRole.Member);

        using var client = _factory.CreateClient();
        var response = await client.PostAsJsonAsync(
            "/api/auth/login",
            new LoginRequest("dojo-bad-password", "user@dojo.test", "WrongPassword!"));

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);

        var error = await response.Content.ReadFromJsonAsync<ApiError>();
        Assert.NotNull(error);
        Assert.Equal("INVALID_CREDENTIALS", error.ErrorCode);
    }

    [Fact]
    public async Task Login_WithEmailContainingAnotherUsersCpfDigits_Returns401Unauthorized()
    {
        await SeedAcademyAndUserAsync(
            slug: "dojo-disjoint-login",
            email: "victim@dojo.test",
            cpf: "12345678901",
            password: "VictimPassword!123",
            role: UserRole.Member);

        using var client = _factory.CreateClient();
        var response = await client.PostAsJsonAsync(
            "/api/auth/login",
            new LoginRequest("dojo-disjoint-login", "12345678901@attacker.test", "VictimPassword!123"));

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);

        var error = await response.Content.ReadFromJsonAsync<ApiError>();
        Assert.NotNull(error);
        Assert.Equal("INVALID_CREDENTIALS", error.ErrorCode);
    }
}
