using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using DojoMaster.Domain.Entities;
using DojoMaster.Domain.Enums;
using DojoMaster.Infrastructure.Gateways;
using DojoMaster.Infrastructure.Persistence;
using DojoMaster.Infrastructure.Security;
using DojoMaster.Services.Abstractions;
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

namespace DojoMaster.Tests.Billing;

public sealed class PlatformAdminAndPaymentGatewayTests
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() }
    };

    private static WebApplicationFactory<Program> CreateIsolatedFactory(
        SqliteConnection connection,
        string? bootstrapToken = null) =>
        new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Testing");
            builder.UseSetting("RateLimiting:Enabled", "false");
            builder.UseSetting("Asaas:ApiKey", "");
            builder.UseSetting("WhatsApp:AccessToken", "");
            builder.UseSetting("Security:EncryptionKey", "test-encryption-key-with-more-than-32-characters-2026!");
            if (!string.IsNullOrWhiteSpace(bootstrapToken))
            {
                builder.UseSetting("Bootstrap:Token", bootstrapToken);
            }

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

    [Fact]
    public void AesGcmSecretProtector_EncryptsWithUniqueNoncesAndRoundTrips()
    {
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Security:EncryptionKey"] = "unit-test-secret-encryption-key-32-chars-minimum!"
            })
            .Build();

        var protector = new AesGcmSecretProtector(config);
        const string secret = "$aact_prod_real_secret_key_9999";

        var c1 = protector.Protect(secret);
        var c2 = protector.Protect(secret);

        Assert.NotEqual(c1, c2);
        Assert.DoesNotContain(secret, c1);
        Assert.StartsWith("v1:", c1);
        Assert.Equal(secret, protector.Unprotect(c1));
        Assert.Equal(secret, protector.Unprotect(c2));
    }

    [Fact]
    public async Task SuperAdminAndAcademyAdmin_AreStrictlyIsolated_AndAcademySuspensionBlocksLogin()
    {
        const string bootstrapSecret = "SuperSecretPlatformBootstrapToken-2026-32Chars!";
        using var connection = new SqliteConnection("DataSource=:memory:");
        connection.Open();
        using var factory = CreateIsolatedFactory(connection, bootstrapSecret);
        using var client = factory.CreateClient();

        // 1. Bootstrap SuperAdmin
        using (var msg = new HttpRequestMessage(HttpMethod.Post, "/api/platform/bootstrap")
        {
            Content = JsonContent.Create(new PlatformBootstrapRequest(
                "Global Owner",
                "owner@platform.dojomaster",
                "GlobalPass2026"))
        })
        {
            msg.Headers.Add("X-Bootstrap-Token", bootstrapSecret);
            var resp = await client.SendAsync(msg);
            Assert.Equal(HttpStatusCode.Created, resp.StatusCode);
        }

        // Second bootstrap attempt MUST return 409
        using (var msg = new HttpRequestMessage(HttpMethod.Post, "/api/platform/bootstrap")
        {
            Content = JsonContent.Create(new PlatformBootstrapRequest(
                "Second Owner",
                "owner2@platform.dojomaster",
                "GlobalPass2026"))
        })
        {
            msg.Headers.Add("X-Bootstrap-Token", bootstrapSecret);
            var resp = await client.SendAsync(msg);
            Assert.Equal(HttpStatusCode.Conflict, resp.StatusCode);
        }

        // 2. SuperAdmin logs in via /api/platform/auth/login (no academySlug)
        var platformLogin = await client.PostAsJsonAsync(
            "/api/platform/auth/login",
            new PlatformLoginRequest("owner@platform.dojomaster", "GlobalPass2026"));
        Assert.Equal(HttpStatusCode.OK, platformLogin.StatusCode);
        var superTokens = await platformLogin.Content.ReadFromJsonAsync<AuthTokenResponse>(JsonOptions);

        using var superClient = factory.CreateClient();
        superClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", superTokens!.AccessToken);

        // SuperAdmin MUST NOT access academy AdminOnly routes (prevents cross-tenant data leak when academy_id is null)
        Assert.Equal(HttpStatusCode.Forbidden, (await superClient.GetAsync("/api/students")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await superClient.GetAsync("/api/academies/me/payment-config")).StatusCode);

        // SuperAdmin creates Academy + initial Manager (Admin)
        var createAcadResp = await superClient.PostAsJsonAsync(
            "/api/platform/academies",
            new PlatformCreateAcademyRequest(
                "Dojo Alpha",
                "dojo-alpha",
                "Gestor Alpha",
                "gestor@alpha.test"));
        Assert.Equal(HttpStatusCode.Created, createAcadResp.StatusCode);
        var createdAcad = await createAcadResp.Content.ReadFromJsonAsync<PlatformCreateAcademyResponse>(JsonOptions);
        Assert.NotNull(createdAcad);

        // Manager logs in, changes initial password, and CANNOT access /api/platform/academies
        using var managerClient = factory.CreateClient();
        var mgrLogin1 = await (await managerClient.PostAsJsonAsync(
            "/api/auth/login",
            new LoginRequest("dojo-alpha", "gestor@alpha.test", createdAcad!.TemporaryPassword)))
            .Content.ReadFromJsonAsync<AuthTokenResponse>(JsonOptions);
        managerClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", mgrLogin1!.AccessToken);

        var mgrChanged = await (await managerClient.PostAsJsonAsync(
            "/api/auth/change-initial-password",
            new ChangeInitialPasswordRequest(createdAcad.TemporaryPassword, "AlphaAdmin2026")))
            .Content.ReadFromJsonAsync<AuthTokenResponse>(JsonOptions);
        managerClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", mgrChanged!.AccessToken);

        Assert.Equal(HttpStatusCode.Forbidden, (await managerClient.GetAsync("/api/platform/academies")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await managerClient.GetAsync("/api/academies/me/payment-config")).StatusCode);

        // SuperAdmin suspends Dojo Alpha -> hidden from public academies & login blocked
        var suspendResp = await superClient.PatchAsJsonAsync(
            $"/api/platform/academies/{createdAcad.Academy.Id}/status",
            new UpdateAcademyStatusRequest(false));
        Assert.Equal(HttpStatusCode.OK, suspendResp.StatusCode);

        var publicAcademies = await (await client.GetAsync("/api/public/academies"))
            .Content.ReadFromJsonAsync<List<AcademyBrandingDto>>(JsonOptions);
        Assert.DoesNotContain(publicAcademies!, a => a.Slug == "dojo-alpha");

        var blockedLogin = await client.PostAsJsonAsync(
            "/api/auth/login",
            new LoginRequest("dojo-alpha", "gestor@alpha.test", "AlphaAdmin2026"));
        Assert.Equal(HttpStatusCode.Unauthorized, blockedLogin.StatusCode);
    }

    [Fact]
    public async Task PaymentGatewayConfig_RequiresPasswordEncryptsAtRestAuditsAndValidatesMultiTenantWebhook()
    {
        using var connection = new SqliteConnection("DataSource=:memory:");
        connection.Open();
        using var factory = CreateIsolatedFactory(connection);

        Guid academyAId;
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var acadA = new Academy { Id = Guid.NewGuid(), Name = "Dojo Pay A", Slug = "dojo-pay-a" };
            var acadB = new Academy { Id = Guid.NewGuid(), Name = "Dojo Pay B", Slug = "dojo-pay-b" };
            academyAId = acadA.Id;

            db.Academies.AddRange(acadA, acadB);
            db.Users.AddRange(
                new User
                {
                    Id = Guid.NewGuid(),
                    AcademyId = acadA.Id,
                    FullName = "Admin A",
                    Email = "admin@a.test",
                    PasswordHash = BCrypt.Net.BCrypt.HashPassword("AdminPass123"),
                    Role = UserRole.Admin,
                    IsActive = true
                },
                new User
                {
                    Id = Guid.NewGuid(),
                    AcademyId = acadB.Id,
                    FullName = "Admin B",
                    Email = "admin@b.test",
                    PasswordHash = BCrypt.Net.BCrypt.HashPassword("AdminPass123"),
                    Role = UserRole.Admin,
                    IsActive = true
                });
            await db.SaveChangesAsync();
        }

        using var clientA = factory.CreateClient();
        var tokensA = await (await clientA.PostAsJsonAsync("/api/auth/login", new LoginRequest("dojo-pay-a", "admin@a.test", "AdminPass123")))
            .Content.ReadFromJsonAsync<AuthTokenResponse>(JsonOptions);
        clientA.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", tokensA!.AccessToken);

        // Wrong admin password rejected
        var wrongPwdResp = await clientA.PutAsJsonAsync(
            "/api/academies/me/payment-config",
            new UpsertPaymentConfigRequest(PaymentGatewayEnvironment.Sandbox, "sandbox_key_valid_9999", "WrongPass!"));
        Assert.Equal(HttpStatusCode.BadRequest, wrongPwdResp.StatusCode);
        var wrongPwdErr = await wrongPwdResp.Content.ReadFromJsonAsync<ApiError>(JsonOptions);
        Assert.Equal("INVALID_CURRENT_PASSWORD", wrongPwdErr!.ErrorCode);

        // Invalid gateway key rejected before saving
        var invalidKeyResp = await clientA.PutAsJsonAsync(
            "/api/academies/me/payment-config",
            new UpsertPaymentConfigRequest(PaymentGatewayEnvironment.Sandbox, "invalid_key_0000", "AdminPass123"));
        Assert.Equal(HttpStatusCode.BadRequest, invalidKeyResp.StatusCode);
        var invalidKeyErr = await invalidKeyResp.Content.ReadFromJsonAsync<ApiError>(JsonOptions);
        Assert.Equal("INVALID_PAYMENT_GATEWAY_CREDENTIALS", invalidKeyErr!.ErrorCode);

        // Valid save succeeds, masks key, returns webhook token once, encrypts in DB, and records audit log
        const string rawApiKey = "sandbox_valid_secret_key_8842";
        var saveResp = await clientA.PutAsJsonAsync(
            "/api/academies/me/payment-config",
            new UpsertPaymentConfigRequest(PaymentGatewayEnvironment.Sandbox, rawApiKey, "AdminPass123"));
        Assert.Equal(HttpStatusCode.OK, saveResp.StatusCode);
        var saved = await saveResp.Content.ReadFromJsonAsync<AcademyPaymentConfigDto>(JsonOptions);
        Assert.NotNull(saved);
        Assert.True(saved!.IsConfigured);
        Assert.False(saved.UsingGlobalFallback);
        Assert.Equal("••••8842", saved.ApiKeyMasked);
        Assert.False(string.IsNullOrWhiteSpace(saved.RevealedWebhookToken));
        Assert.Single(saved.AuditLogs);
        Assert.Equal("Configured", saved.AuditLogs[0].Action);

        // Subsequent GET NEVER exposes plaintext API key or webhook token
        var getResp = await (await clientA.GetAsync("/api/academies/me/payment-config"))
            .Content.ReadFromJsonAsync<AcademyPaymentConfigDto>(JsonOptions);
        Assert.Null(getResp!.RevealedWebhookToken);
        Assert.Equal("••••8842", getResp.ApiKeyMasked);

        // Verify DB ciphertext does NOT contain plaintext API key
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var dbRow = await db.AcademyPaymentConfigs.IgnoreQueryFilters().FirstAsync(c => c.AcademyId == academyAId);
            Assert.StartsWith("v1:", dbRow.EncryptedApiKey);
            Assert.DoesNotContain(rawApiKey, dbRow.EncryptedApiKey);
        }

        // Multi-tenant webhook: wrong slug or wrong token returns 401; correct token for dojo-pay-a passes auth
        using var webhookClient = factory.CreateClient();
        var dummyPayload = new AsaasWebhookPayload(
            "evt_unknown_1",
            "PAYMENT_CONFIRMED",
            new AsaasWebhookPayment("chg_not_found", 100m, 100m, "CONFIRMED", DateTime.UtcNow, DateTime.UtcNow));

        using (var wrongTenantReq = new HttpRequestMessage(HttpMethod.Post, "/api/webhooks/asaas/dojo-pay-b")
        {
            Content = JsonContent.Create(dummyPayload)
        })
        {
            wrongTenantReq.Headers.Add("asaas-access-token", saved.RevealedWebhookToken!);
            var resp = await webhookClient.SendAsync(wrongTenantReq);
            Assert.Equal(HttpStatusCode.Unauthorized, resp.StatusCode);
        }

        using (var okTenantReq = new HttpRequestMessage(HttpMethod.Post, "/api/webhooks/asaas/dojo-pay-a")
        {
            Content = JsonContent.Create(dummyPayload)
        })
        {
            okTenantReq.Headers.Add("asaas-access-token", saved.RevealedWebhookToken!);
            var resp = await webhookClient.SendAsync(okTenantReq);
            // 404 INVOICE_NOT_FOUND proves webhook token authentication SUCCEEDED!
            Assert.Equal(HttpStatusCode.NotFound, resp.StatusCode);
        }

        // Rotate webhook token invalidates previous token immediately
        var rotateResp = await clientA.PostAsJsonAsync(
            "/api/academies/me/payment-config/rotate-webhook-token",
            new RotateWebhookTokenRequest("AdminPass123"));
        Assert.Equal(HttpStatusCode.OK, rotateResp.StatusCode);
        var rotated = await rotateResp.Content.ReadFromJsonAsync<RotateWebhookTokenResponse>(JsonOptions);
        Assert.NotEqual(saved.RevealedWebhookToken, rotated!.WebhookToken);

        using (var oldTokenReq = new HttpRequestMessage(HttpMethod.Post, "/api/webhooks/asaas/dojo-pay-a")
        {
            Content = JsonContent.Create(dummyPayload)
        })
        {
            oldTokenReq.Headers.Add("asaas-access-token", saved.RevealedWebhookToken!);
            var resp = await webhookClient.SendAsync(oldTokenReq);
            Assert.Equal(HttpStatusCode.Unauthorized, resp.StatusCode);
        }
    }

    [Fact]
    public async Task Phase3_ExternalCustomerReuse_SyncWithoutWebhook_AndRecurringBillingWorker()
    {
        using var connection = new SqliteConnection("DataSource=:memory:");
        connection.Open();
        using var factory = CreateIsolatedFactory(connection);

        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var acad = new Academy { Id = Guid.NewGuid(), Name = "Dojo Asaas Cycle", Slug = "dojo-cycle" };
            db.Academies.Add(acad);
            db.Users.Add(new User
            {
                Id = Guid.NewGuid(),
                AcademyId = acad.Id,
                FullName = "Admin Cycle",
                Email = "admin@cycle.test",
                PasswordHash = BCrypt.Net.BCrypt.HashPassword("AdminPass123"),
                Role = UserRole.Admin,
                IsActive = true
            });
            await db.SaveChangesAsync();
        }

        using var client = factory.CreateClient();
        var tokens = await (await client.PostAsJsonAsync("/api/auth/login", new LoginRequest("dojo-cycle", "admin@cycle.test", "AdminPass123")))
            .Content.ReadFromJsonAsync<AuthTokenResponse>(JsonOptions);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", tokens!.AccessToken);

        var plan = await (await client.PostAsJsonAsync("/api/plans", new CreatePlanRequest("Mensal", PlanType.Mensal, 20000)))
            .Content.ReadFromJsonAsync<PlanDto>(JsonOptions);

        var student = (await (await client.PostAsJsonAsync(
            "/api/students/quick",
            new QuickCreateStudentRequest("Marcos Silva", "12345678901", new DateOnly(1992, 4, 1), Sex.M, "marcos@cycle.test", "11999990000")))
            .Content.ReadFromJsonAsync<QuickCreateStudentResponse>(JsonOptions))!.Student;

        // Create subscription -> saves ExternalCustomerId on Student
        var subResp = await client.PostAsJsonAsync(
            "/api/subscriptions",
            new CreateSubscriptionRequest(student.Id, plan!.Id, PaymentMethodPreference.Pix, 0, 15, new DateOnly(2026, 11, 15), null));
        Assert.Equal(HttpStatusCode.Created, subResp.StatusCode);
        var sub = await subResp.Content.ReadFromJsonAsync<SubscriptionDto>(JsonOptions);
        var initialInvoice = sub!.InitialInvoice!;

        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var dbStudent = await db.Students.IgnoreQueryFilters().FirstAsync(s => s.Id == student.Id);
            Assert.False(string.IsNullOrWhiteSpace(dbStudent.ExternalCustomerId));

            // Simulate Asaas marking payment RECEIVED (without webhook!)
            var fakeGateway = scope.ServiceProvider.GetRequiredService<FakePaymentGateway>();
            fakeGateway.SetChargeStatusOverride(
                initialInvoice.ExternalChargeId!,
                new GatewayChargeStatusResult(initialInvoice.ExternalChargeId!, "RECEIVED", 20000, new DateTime(2026, 11, 14, 15, 0, 0, DateTimeKind.Utc)));
        }

        // Manual sync reconciles Paid status without webhook, and second sync is idempotent
        var sync1 = await client.PostAsync($"/api/invoices/{initialInvoice.Id}/sync-gateway", null);
        Assert.Equal(HttpStatusCode.OK, sync1.StatusCode);
        var synced1 = await sync1.Content.ReadFromJsonAsync<InvoiceDto>(JsonOptions);
        Assert.Equal("Paid", synced1!.Status);
        Assert.Equal(20000, synced1.PaidAmountCents);

        var sync2 = await client.PostAsync($"/api/invoices/{initialInvoice.Id}/sync-gateway", null);
        Assert.Equal(HttpStatusCode.OK, sync2.StatusCode);
        var synced2 = await sync2.Content.ReadFromJsonAsync<InvoiceDto>(JsonOptions);
        Assert.Equal(synced1.PaidAtUtc, synced2!.PaidAtUtc);

        // RecurringBillingService generates December invoice idempotently when run on 2026-12-08 (7 days before dueDay 15)
        using (var scope = factory.Services.CreateScope())
        {
            var recurring = scope.ServiceProvider.GetRequiredService<IRecurringBillingService>();
            var createdRun1 = await recurring.GenerateUpcomingInvoicesAsync(new DateOnly(2026, 12, 8), lookaheadDays: 10);
            var createdRun2 = await recurring.GenerateUpcomingInvoicesAsync(new DateOnly(2026, 12, 8), lookaheadDays: 10);

            Assert.Equal(1, createdRun1);
            Assert.Equal(0, createdRun2);
        }

        // Verify December invoice exists in /api/invoices
        var decInvoices = await (await client.GetAsync("/api/invoices?month=12&year=2026"))
            .Content.ReadFromJsonAsync<List<InvoiceDto>>(JsonOptions);
        Assert.Single(decInvoices!);
        Assert.Equal(new DateOnly(2026, 12, 15), decInvoices![0].DueDate);
    }
}
