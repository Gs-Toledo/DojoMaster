using System.Net;
using System.Net.Http.Json;
using DojoMaster.Api.Configuration;
using DojoMaster.Infrastructure.Persistence;
using DojoMaster.Services.Common;
using DojoMaster.Services.DTOs;
using DojoMaster.Services.Services;
using DojoMaster.Tests.Infrastructure;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Xunit;

namespace DojoMaster.Tests.Security;

public sealed class ProductionReadinessTests
{
    [Fact]
    public void ProductionStartupValidator_MissingOrDevSecrets_CollectsAllFailClosedErrors()
    {
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Jwt:Key"] = "DojoMaster-Dev-Super-Secret-Signing-Key-Change-In-Prod-2026!",
                ["ConnectionStrings:DefaultConnection"] = "Host=localhost;Port=5432;Database=dojomaster;Username=dojomaster;Password=dojomaster",
                ["Asaas:ApiKey"] = "",
                ["Asaas:WebhookAccessToken"] = "dev-asaas-webhook-token",
                ["WhatsApp:AccessToken"] = "",
                ["WhatsApp:PhoneNumberId"] = "",
                ["WhatsApp:AppSecret"] = "",
                ["WhatsApp:WebhookVerifyToken"] = "dev-whatsapp-verify-token",
                ["Storage:Provider"] = "Local",
                ["Email:Provider"] = "Fake",
                ["Cors:AllowedOrigins:0"] = "*"
            })
            .Build();

        var errors = ProductionStartupValidator.CollectProductionErrors(config);

        Assert.True(errors.Count >= 8);
        Assert.Contains(errors, e => e.Contains("Jwt:Key"));
        Assert.Contains(errors, e => e.Contains("Asaas:ApiKey"));
        Assert.Contains(errors, e => e.Contains("WhatsApp:AppSecret"));
        Assert.Contains(errors, e => e.Contains("Storage:Provider"));
        Assert.Contains(errors, e => e.Contains("Email:Provider"));
        Assert.Contains(errors, e => e.Contains("Cors:AllowedOrigins"));

        Assert.Throws<InvalidOperationException>(() =>
            ProductionStartupValidator.ValidateOrThrow(config, isProduction: true));
    }

    [Fact]
    public void ProductionStartupValidator_ValidProductionConfig_PassesWithZeroErrors()
    {
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Jwt:Key"] = "a-very-strong-production-jwt-signing-key-with-64-characters-1234",
                ["Security:EncryptionKey"] = "another-very-strong-32-plus-char-encryption-key-2026!",
                ["ConnectionStrings:DefaultConnection"] = "Host=db.prod.dojomaster.com;Port=5432;Database=dojomaster;Username=app;Password=ultra-secret",
                ["Asaas:ApiKey"] = "$aact_prod_real_key",
                ["Asaas:WebhookAccessToken"] = "prod-asaas-webhook-secret-999",
                ["WhatsApp:AccessToken"] = "EAAG_prod_token",
                ["WhatsApp:PhoneNumberId"] = "1234567890",
                ["WhatsApp:AppSecret"] = "meta-prod-app-secret",
                ["WhatsApp:WebhookVerifyToken"] = "meta-prod-verify-token",
                ["Storage:Provider"] = "S3",
                ["Storage:S3:BucketName"] = "dojomaster-prod",
                ["Storage:S3:AccessKeyId"] = "AKIA_PROD",
                ["Storage:S3:SecretAccessKey"] = "SECRET_PROD",
                ["Email:Provider"] = "Resend",
                ["Email:ResendApiKey"] = "re_prod_123",
                ["Cors:AllowedOrigins:0"] = "https://app.dojomaster.com.br"
            })
            .Build();

        var errors = ProductionStartupValidator.CollectProductionErrors(config);
        Assert.Empty(errors);
        ProductionStartupValidator.ValidateOrThrow(config, isProduction: true);
    }

    [Fact]
    public async Task HealthEndpoint_ReturnsHealthyWithConnectedDatabase()
    {
        using var factory = new ApiTestFactory();
        using var client = factory.CreateClient();

        var response = await client.GetAsync("/health");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var body = await response.Content.ReadAsStringAsync();
        Assert.Contains("Healthy", body);
        Assert.Contains("Connected", body);
    }

    [Fact]
    public async Task RateLimiting_ExceedingLoginLimit_Returns429WithApiError()
    {
        using var connection = new SqliteConnection("DataSource=:memory:");
        connection.Open();

        using var factory = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Testing");
            builder.UseSetting("RateLimiting:Enabled", "true");
            builder.UseSetting("RateLimiting:AuthLogin:PermitLimit", "2");
            builder.UseSetting("RateLimiting:AuthLogin:WindowSeconds", "60");
            builder.ConfigureServices(services =>
            {
                services.RemoveAll<DbContextOptions<AppDbContext>>();
                services.RemoveAll<IDbContextOptionsConfiguration<AppDbContext>>();
                services.AddDbContext<AppDbContext>(o => o.UseSqlite(connection));

                using var sp = services.BuildServiceProvider();
                using var scope = sp.CreateScope();
                scope.ServiceProvider.GetRequiredService<AppDbContext>().Database.EnsureCreated();
            });
        });

        using var client = factory.CreateClient();
        var payload = new LoginRequest("any-dojo", "a@b.com", "wrong");

        var r1 = await client.PostAsJsonAsync("/api/auth/login", payload);
        var r2 = await client.PostAsJsonAsync("/api/auth/login", payload);
        var r3 = await client.PostAsJsonAsync("/api/auth/login", payload);

        Assert.Equal(HttpStatusCode.Unauthorized, r1.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, r2.StatusCode);
        Assert.Equal(HttpStatusCode.TooManyRequests, r3.StatusCode);

        var err = await r3.Content.ReadFromJsonAsync<ApiError>();
        Assert.Equal("RATE_LIMIT_EXCEEDED", err!.ErrorCode);
    }

    [Fact]
    public async Task BootstrapAdmin_ValidTokenCreatesFirstAdminAndBlocksSubsequentCalls()
    {
        const string bootstrapSecret = "SuperSecretBootstrapToken-2026-AtLeast24Chars!";

        using var connection = new SqliteConnection("DataSource=:memory:");
        connection.Open();

        using var factory = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Testing");
            builder.UseSetting("RateLimiting:Enabled", "false");
            builder.UseSetting("Bootstrap:Token", bootstrapSecret);
            builder.ConfigureServices(services =>
            {
                services.RemoveAll<DbContextOptions<AppDbContext>>();
                services.RemoveAll<IDbContextOptionsConfiguration<AppDbContext>>();
                services.AddDbContext<AppDbContext>(o => o.UseSqlite(connection));

                using var sp = services.BuildServiceProvider();
                using var scope = sp.CreateScope();
                scope.ServiceProvider.GetRequiredService<AppDbContext>().Database.EnsureCreated();
            });
        });

        using var client = factory.CreateClient();
        var req = new BootstrapAdminRequest(
            "Dojo Central",
            "dojo-central",
            "Mestre Admin",
            "mestre@dojocentral.com",
            "MasterPass2026",
            "11999999999");

        // Wrong token rejected
        using var badMsg = new HttpRequestMessage(HttpMethod.Post, "/api/bootstrap/admin")
        {
            Content = JsonContent.Create(req)
        };
        badMsg.Headers.Add("X-Bootstrap-Token", "wrong-token");
        var badResp = await client.SendAsync(badMsg);
        Assert.Equal(HttpStatusCode.Forbidden, badResp.StatusCode);

        // Correct token succeeds
        using var okMsg = new HttpRequestMessage(HttpMethod.Post, "/api/bootstrap/admin")
        {
            Content = JsonContent.Create(req)
        };
        okMsg.Headers.Add("X-Bootstrap-Token", bootstrapSecret);
        var okResp = await client.SendAsync(okMsg);
        Assert.Equal(HttpStatusCode.Created, okResp.StatusCode);

        // Second call must be rejected with 409 Conflict
        using var secondMsg = new HttpRequestMessage(HttpMethod.Post, "/api/bootstrap/admin")
        {
            Content = JsonContent.Create(req with { AcademySlug = "dojo-other" })
        };
        secondMsg.Headers.Add("X-Bootstrap-Token", bootstrapSecret);
        var secondResp = await client.SendAsync(secondMsg);
        Assert.Equal(HttpStatusCode.Conflict, secondResp.StatusCode);
        var conflictErr = await secondResp.Content.ReadFromJsonAsync<ApiError>();
        Assert.Equal("BOOTSTRAP_ALREADY_COMPLETED", conflictErr!.ErrorCode);
    }
}
