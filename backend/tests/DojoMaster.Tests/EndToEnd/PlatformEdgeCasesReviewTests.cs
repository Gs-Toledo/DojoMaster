using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using DojoMaster.Domain.Entities;
using DojoMaster.Domain.Enums;
using DojoMaster.Infrastructure.Email;
using DojoMaster.Infrastructure.Excel;
using DojoMaster.Infrastructure.Gateways;
using DojoMaster.Infrastructure.Persistence;
using DojoMaster.Services.Abstractions;
using DojoMaster.Services.Common;
using DojoMaster.Services.DTOs;
using DojoMaster.Services.Services;
using DojoMaster.Tests.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace DojoMaster.Tests.EndToEnd;

public sealed class PlatformEdgeCasesReviewTests : IClassFixture<ApiTestFactory>
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() }
    };

    private readonly ApiTestFactory _factory;

    public PlatformEdgeCasesReviewTests(ApiTestFactory factory)
    {
        _factory = factory;
    }

    private async Task<(Academy Academy, string AdminToken)> SeedAdminAsync(string slug)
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

        var admin = new User
        {
            Id = Guid.NewGuid(),
            AcademyId = academy.Id,
            FullName = $"Admin {slug}",
            Email = $"admin@{slug}.test",
            PasswordHash = BCrypt.Net.BCrypt.HashPassword("AdminPass123"),
            Role = UserRole.Admin,
            IsActive = true
        };

        db.Academies.Add(academy);
        db.Users.Add(admin);
        await db.SaveChangesAsync();

        using var client = _factory.CreateClient();
        var loginResp = await client.PostAsJsonAsync(
            "/api/auth/login",
            new LoginRequest(slug, admin.Email, "AdminPass123"));
        var tokens = await loginResp.Content.ReadFromJsonAsync<AuthTokenResponse>(JsonOptions);
        return (academy, tokens!.AccessToken);
    }

    [Fact]
    public async Task CrossTenantAndRbac_NewEndpoints_StrictlyEnforceTenantIsolationAndAdminPolicy()
    {
        var (_, tokenA) = await SeedAdminAsync("dojo-iso-a");
        var (_, tokenB) = await SeedAdminAsync("dojo-iso-b");

        using var clientA = _factory.CreateClient();
        clientA.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", tokenA);

        var planA = await (await clientA.PostAsJsonAsync("/api/plans", new CreatePlanRequest("Mensal A", PlanType.Mensal, 15000)))
            .Content.ReadFromJsonAsync<PlanDto>(JsonOptions);
        var quickA = await (await clientA.PostAsJsonAsync("/api/students/quick", new QuickCreateStudentRequest(
            "Aluno A", null, new DateOnly(1995, 3, 10), Sex.M, "alunoa@iso.test", "11999990001", false, null, planA!.Id, PaymentMethodPreference.Pix, 10)))
            .Content.ReadFromJsonAsync<QuickCreateStudentResponse>(JsonOptions);
        var subsA = await (await clientA.GetAsync($"/api/subscriptions?studentId={quickA!.Student.Id}"))
            .Content.ReadFromJsonAsync<List<SubscriptionDto>>(JsonOptions);
        var subIdA = subsA![0].Id;

        // Admin of Academy B MUST NOT be able to edit student, create standalone invoice, or edit/cancel subscription of Academy A
        using var clientB = _factory.CreateClient();
        clientB.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", tokenB);

        Assert.Equal(
            HttpStatusCode.NotFound,
            (await clientB.PutAsJsonAsync($"/api/students/{quickA.Student.Id}", new UpdateStudentRequest(FullName: "Hacked"))).StatusCode);

        Assert.Equal(
            HttpStatusCode.NotFound,
            (await clientB.PostAsJsonAsync("/api/invoices/standalone", new CreateStandaloneInvoiceRequest(
                quickA.Student.Id, 5000, new DateOnly(2026, 12, 20), PaymentMethodPreference.Cash, "Hacked"))).StatusCode);

        Assert.Equal(
            HttpStatusCode.NotFound,
            (await clientB.PutAsJsonAsync($"/api/subscriptions/{subIdA}", new UpdateSubscriptionRequest(DueDay: 20))).StatusCode);

        Assert.Equal(
            HttpStatusCode.NotFound,
            (await clientB.PostAsJsonAsync($"/api/subscriptions/{subIdA}/cancel", new CancelSubscriptionRequest("Hacked"))).StatusCode);

        // Member (after changing initial password) MUST receive 403 on all AdminOnly endpoints
        using var memberClient = _factory.CreateClient();
        var memberLogin = await (await memberClient.PostAsJsonAsync(
            "/api/auth/login",
            new LoginRequest("dojo-iso-a", "alunoa@iso.test", quickA.TemporaryPassword!)))
            .Content.ReadFromJsonAsync<AuthTokenResponse>(JsonOptions);
        memberClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", memberLogin!.AccessToken);
        var memberChanged = await (await memberClient.PostAsJsonAsync(
            "/api/auth/change-initial-password",
            new ChangeInitialPasswordRequest(quickA.TemporaryPassword!, "MemberNew2026")))
            .Content.ReadFromJsonAsync<AuthTokenResponse>(JsonOptions);
        memberClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", memberChanged!.AccessToken);

        Assert.Equal(
            HttpStatusCode.Forbidden,
            (await memberClient.GetAsync("/api/students/import-template")).StatusCode);
        Assert.Equal(
            HttpStatusCode.Forbidden,
            (await memberClient.PostAsJsonAsync("/api/invoices/standalone", new CreateStandaloneInvoiceRequest(
                quickA.Student.Id, 5000, new DateOnly(2026, 12, 20), PaymentMethodPreference.Cash, "Self"))).StatusCode);
    }

    [Fact]
    public async Task MustChangePassword_CannotBeBypassedByRefresh_AndIsClearedByEmailPasswordReset()
    {
        var fakeEmail = _factory.Services.GetRequiredService<FakeEmailSender>();
        fakeEmail.Clear();

        var (academy, adminToken) = await SeedAdminAsync("dojo-edge-pwd");
        using var adminClient = _factory.CreateClient();
        adminClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", adminToken);

        var created = await (await adminClient.PostAsJsonAsync(
            "/api/students/quick",
            new QuickCreateStudentRequest("Pedro Acesso", null, new DateOnly(1996, 6, 15), Sex.M, "pedro@edge.test", null)))
            .Content.ReadFromJsonAsync<QuickCreateStudentResponse>(JsonOptions);

        using var userClient = _factory.CreateClient();
        var tokens1 = await (await userClient.PostAsJsonAsync(
            "/api/auth/login",
            new LoginRequest(academy.Slug, "pedro@edge.test", created!.TemporaryPassword!)))
            .Content.ReadFromJsonAsync<AuthTokenResponse>(JsonOptions);

        // Edge case 1: refreshing token BEFORE changing initial password must NOT bypass MustChangePassword
        var tokens2 = await (await userClient.PostAsJsonAsync(
            "/api/auth/refresh",
            new RefreshRequest(tokens1!.RefreshToken)))
            .Content.ReadFromJsonAsync<AuthTokenResponse>(JsonOptions);

        userClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", tokens2!.AccessToken);
        var stillBlocked = await userClient.GetAsync("/api/me/profiles");
        Assert.Equal(HttpStatusCode.Forbidden, stillBlocked.StatusCode);
        var blockedErr = await stillBlocked.Content.ReadFromJsonAsync<ApiError>(JsonOptions);
        Assert.Equal("PASSWORD_CHANGE_REQUIRED", blockedErr!.ErrorCode);

        // Edge case 2: completing forgot-password + reset-password clears MustChangePassword = false
        await userClient.PostAsJsonAsync("/api/auth/forgot-password", new ForgotPasswordRequest(academy.Slug, "pedro@edge.test"));
        var email = fakeEmail.SentMessages.Last(m => m.ToEmail == "pedro@edge.test");
        var match = Regex.Match(email.TextBody, @"token=([a-f0-9]+)", RegexOptions.IgnoreCase);
        Assert.True(match.Success);

        var resetResp = await userClient.PostAsJsonAsync(
            "/api/auth/reset-password",
            new ResetPasswordRequest(match.Groups[1].Value, "RecoveredPass99"));
        Assert.Equal(HttpStatusCode.OK, resetResp.StatusCode);

        var postResetTokens = await (await userClient.PostAsJsonAsync(
            "/api/auth/login",
            new LoginRequest(academy.Slug, "pedro@edge.test", "RecoveredPass99")))
            .Content.ReadFromJsonAsync<AuthTokenResponse>(JsonOptions);

        userClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", postResetTokens!.AccessToken);
        var profilesResp = await userClient.GetAsync("/api/me/profiles");
        Assert.Equal(HttpStatusCode.OK, profilesResp.StatusCode);
    }

    [Fact]
    public async Task ExcelImport_TwoMinorSiblingsWithSameGuardian_SharesSingleGuardianAndExposesBothProfiles()
    {
        var (academy, adminToken) = await SeedAdminAsync("dojo-edge-siblings");
        using var adminClient = _factory.CreateClient();
        adminClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", adminToken);

        var workbook = new MinimalXlsxWorkbookService();
        var xlsx = workbook.BuildWorkbook(
        [
            new ExcelSheetData("Alunos",
            [
                ["NomeCompleto", "CPF", "DataNascimento", "Sexo", "Email", "WhatsApp", "Modalidades", "Plano", "FormaPagamento", "DiaVencimento", "BolsistaOuIsento", "ResponsavelNome", "ResponsavelCPF", "ResponsavelEmail", "ResponsavelWhatsApp"],
                ["Enzo Kids", "", "10/03/2017", "M", "", "", "", "", "Pix", "10", "Nao", "Carlos Pai", "99988877766", "pai@familia.test", "11988880000"],
                ["Valentina Kids", "", "22/07/2019", "F", "", "", "", "", "Pix", "10", "Nao", "Carlos Pai", "99988877766", "pai@familia.test", "11988880000"]
            ])
        ]);

        using var form = new MultipartFormDataContent();
        form.Add(new ByteArrayContent(xlsx), "file", "irmaos.xlsx");
        var importResp = await adminClient.PostAsync("/api/students/import?dryRun=false", form);
        Assert.Equal(HttpStatusCode.OK, importResp.StatusCode);

        var result = await importResp.Content.ReadFromJsonAsync<StudentImportResultDto>(JsonOptions);
        Assert.Equal(2, result!.ImportedCount);
        var tempPwd = result.Rows[0].TemporaryPassword;
        Assert.False(string.IsNullOrWhiteSpace(tempPwd));
        // Second sibling reused existing guardian user -> no second temp password generated
        Assert.Null(result.Rows[1].TemporaryPassword);

        // Guardian logs in, changes initial password, and sees BOTH minor profiles on /api/me/profiles
        using var guardianClient = _factory.CreateClient();
        var gLogin = await (await guardianClient.PostAsJsonAsync(
            "/api/auth/login",
            new LoginRequest(academy.Slug, "pai@familia.test", tempPwd!)))
            .Content.ReadFromJsonAsync<AuthTokenResponse>(JsonOptions);
        guardianClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", gLogin!.AccessToken);

        var gChanged = await (await guardianClient.PostAsJsonAsync(
            "/api/auth/change-initial-password",
            new ChangeInitialPasswordRequest(tempPwd!, "Familia2026")))
            .Content.ReadFromJsonAsync<AuthTokenResponse>(JsonOptions);
        guardianClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", gChanged!.AccessToken);

        var profiles = await (await guardianClient.GetAsync("/api/me/profiles"))
            .Content.ReadFromJsonAsync<List<StudentDetailDto>>(JsonOptions);
        Assert.Equal(2, profiles!.Count);
        Assert.Contains(profiles, p => p.FullName == "Enzo Kids");
        Assert.Contains(profiles, p => p.FullName == "Valentina Kids");
    }

    [Fact]
    public async Task WhatsAppBot_SkipsExemptStudent_AndStudentEmailUpdateSyncsLogin()
    {
        var (academy, adminToken) = await SeedAdminAsync("dojo-edge-bot");
        using var adminClient = _factory.CreateClient();
        adminClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", adminToken);

        var created = await (await adminClient.PostAsJsonAsync(
            "/api/students/quick",
            new QuickCreateStudentRequest("Bolsista Bot", null, new DateOnly(1995, 1, 1), Sex.M, "old@bot.test", "11977776666", IsExempt: true)))
            .Content.ReadFromJsonAsync<QuickCreateStudentResponse>(JsonOptions);

        // Even if a legacy pending invoice exists for an exempt student, WhatsApp bot MUST skip it
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            db.BillingNotificationRules.Add(new BillingNotificationRule
            {
                AcademyId = academy.Id,
                TriggerType = NotificationTriggerType.OnDueDate,
                DaysOffset = 0,
                TemplateName = "cobranca_vencimento",
                IsActive = true
            });
            db.Invoices.Add(new Invoice
            {
                AcademyId = academy.Id,
                StudentId = created!.Student.Id,
                AmountCents = 15000,
                DueDate = today,
                Status = InvoiceStatus.Pending
            });
            await db.SaveChangesAsync();

            var fakeWa = scope.ServiceProvider.GetRequiredService<FakeWhatsAppClient>();
            var beforeCount = fakeWa.SentMessages.Count;
            var botService = scope.ServiceProvider.GetRequiredService<IBillingNotificationService>();
            var sent = await botService.ProcessDueNotificationsAsync(today);
            Assert.Equal(0, sent);
            Assert.Equal(beforeCount, fakeWa.SentMessages.Count);
        }

        // Updating student email via PUT /api/students/{id} syncs User.Email for login
        var editResp = await adminClient.PutAsJsonAsync(
            $"/api/students/{created!.Student.Id}",
            new UpdateStudentRequest(Email: "new@bot.test"));
        Assert.Equal(HttpStatusCode.OK, editResp.StatusCode);

        using var anonClient = _factory.CreateClient();
        Assert.Equal(
            HttpStatusCode.Unauthorized,
            (await anonClient.PostAsJsonAsync("/api/auth/login", new LoginRequest(academy.Slug, "old@bot.test", created.TemporaryPassword!))).StatusCode);
        Assert.Equal(
            HttpStatusCode.OK,
            (await anonClient.PostAsJsonAsync("/api/auth/login", new LoginRequest(academy.Slug, "new@bot.test", created.TemporaryPassword!))).StatusCode);
    }
}
