using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using DojoMaster.Domain.Entities;
using DojoMaster.Domain.Enums;
using DojoMaster.Infrastructure.Persistence;
using DojoMaster.Services.Common;
using DojoMaster.Services.DTOs;
using DojoMaster.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace DojoMaster.Tests.Billing;

public sealed class MvpOperationsTests : IClassFixture<ApiTestFactory>
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() }
    };

    private readonly ApiTestFactory _factory;

    public MvpOperationsTests(ApiTestFactory factory)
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
            FullName = "Admin Teste",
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
        Assert.Equal(HttpStatusCode.OK, loginResp.StatusCode);
        var tokens = await loginResp.Content.ReadFromJsonAsync<AuthTokenResponse>(JsonOptions);
        return (academy, tokens!.AccessToken);
    }

    [Fact]
    public async Task QuickCreateEditAndExemptStudent_CancelsOpenBillingAndBlocksNewCharges()
    {
        var (_, token) = await SeedAdminAsync("dojo-mvp-exempt");
        using var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        // Create plan
        var planResp = await client.PostAsJsonAsync(
            "/api/plans",
            new CreatePlanRequest("Plano Mensal", PlanType.Mensal, 20000));
        Assert.Equal(HttpStatusCode.Created, planResp.StatusCode);
        var plan = await planResp.Content.ReadFromJsonAsync<PlanDto>(JsonOptions);

        // Quick-create student with plan
        var quickResp = await client.PostAsJsonAsync(
            "/api/students/quick",
            new QuickCreateStudentRequest(
                FullName: "Lucas Bolsista",
                Cpf: "12345678901",
                BirthDate: new DateOnly(2000, 5, 10),
                Sex: Sex.M,
                Email: "lucas@dojo.test",
                Phone: "11999990001",
                IsExempt: false,
                PlanId: plan!.Id,
                PaymentMethod: PaymentMethodPreference.Pix,
                DueDay: 10));
        Assert.Equal(HttpStatusCode.Created, quickResp.StatusCode);
        var created = await quickResp.Content.ReadFromJsonAsync<QuickCreateStudentResponse>(JsonOptions);
        Assert.NotNull(created);
        Assert.False(string.IsNullOrWhiteSpace(created!.TemporaryPassword));
        Assert.False(created.Student.IsExempt);

        // Verify user created with MustChangePassword = true
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var user = await db.Users.IgnoreQueryFilters().FirstAsync(u => u.Id == created.Student.UserId);
            Assert.True(user.MustChangePassword);
        }

        // Update student: edit email/phone AND mark IsExempt = true
        var editResp = await client.PutAsJsonAsync(
            $"/api/students/{created.Student.Id}",
            new UpdateStudentRequest(
                FullName: "Lucas Silva",
                Email: "lucas.silva@dojo.test",
                Phone: "11988887777",
                IsExempt: true));
        Assert.Equal(HttpStatusCode.OK, editResp.StatusCode);
        var updated = await editResp.Content.ReadFromJsonAsync<StudentDetailDto>(JsonOptions);
        Assert.True(updated!.IsExempt);
        Assert.Equal("lucas.silva@dojo.test", updated.Email);

        // Open invoice and subscription must have been canceled automatically
        var invoicesResp = await client.GetAsync($"/api/invoices?studentId={created.Student.Id}");
        var invoices = await invoicesResp.Content.ReadFromJsonAsync<List<InvoiceDto>>(JsonOptions);
        Assert.Single(invoices!);
        Assert.Equal("Canceled", invoices![0].Status);

        // Attempting new subscription or standalone invoice for exempt student must return 409 STUDENT_IS_EXEMPT
        var subBlocked = await client.PostAsJsonAsync(
            "/api/subscriptions",
            new CreateSubscriptionRequest(created.Student.Id, plan.Id, PaymentMethodPreference.Pix, 0, 10, null, null));
        Assert.Equal(HttpStatusCode.Conflict, subBlocked.StatusCode);
        var subErr = await subBlocked.Content.ReadFromJsonAsync<ApiError>(JsonOptions);
        Assert.Equal("STUDENT_IS_EXEMPT", subErr!.ErrorCode);

        var invBlocked = await client.PostAsJsonAsync(
            "/api/invoices/standalone",
            new CreateStandaloneInvoiceRequest(
                created.Student.Id,
                5000,
                DateOnly.FromDateTime(DateTime.UtcNow.AddDays(5)),
                PaymentMethodPreference.Pix,
                "Taxa de matrícula"));
        Assert.Equal(HttpStatusCode.Conflict, invBlocked.StatusCode);
        var invErr = await invBlocked.Content.ReadFromJsonAsync<ApiError>(JsonOptions);
        Assert.Equal("STUDENT_IS_EXEMPT", invErr!.ErrorCode);
    }

    [Fact]
    public async Task StandaloneInvoiceAndSubscriptionUpdateCancel_EnforcesRulesAndEdgeCases()
    {
        var (_, token) = await SeedAdminAsync("dojo-mvp-billing");
        using var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        var plan1 = await (await client.PostAsJsonAsync(
            "/api/plans",
            new CreatePlanRequest("Básico", PlanType.Mensal, 15000)))
            .Content.ReadFromJsonAsync<PlanDto>(JsonOptions);
        var plan2 = await (await client.PostAsJsonAsync(
            "/api/plans",
            new CreatePlanRequest("Avançado", PlanType.Mensal, 25000)))
            .Content.ReadFromJsonAsync<PlanDto>(JsonOptions);

        var studentResp = await client.PostAsJsonAsync(
            "/api/students/quick",
            new QuickCreateStudentRequest("Ana Maria", null, new DateOnly(1998, 2, 14), Sex.F, "ana@dojo.test", "11911112222"));
        var student = (await studentResp.Content.ReadFromJsonAsync<QuickCreateStudentResponse>(JsonOptions))!.Student;

        // Standalone invoice rejects CreditCardRecurring and non-positive amount
        var badStandalone = await client.PostAsJsonAsync(
            "/api/invoices/standalone",
            new CreateStandaloneInvoiceRequest(student.Id, 10000, new DateOnly(2026, 12, 15), PaymentMethodPreference.CreditCardRecurring, "Kimono"));
        Assert.Equal(HttpStatusCode.BadRequest, badStandalone.StatusCode);

        // Valid standalone Pix invoice succeeds with description and PixCopyPaste
        var okStandalone = await client.PostAsJsonAsync(
            "/api/invoices/standalone",
            new CreateStandaloneInvoiceRequest(student.Id, 18000, new DateOnly(2026, 12, 20), PaymentMethodPreference.Pix, "Kimono Oficial"));
        Assert.Equal(HttpStatusCode.Created, okStandalone.StatusCode);
        var standaloneInvoice = await okStandalone.Content.ReadFromJsonAsync<InvoiceDto>(JsonOptions);
        Assert.Equal("Kimono Oficial", standaloneInvoice!.Description);
        Assert.Null(standaloneInvoice.SubscriptionId);
        Assert.False(string.IsNullOrWhiteSpace(standaloneInvoice.PixCopyPaste));

        // Create subscription, update plan + dueDay + method, then cancel
        var subCreate = await client.PostAsJsonAsync(
            "/api/subscriptions",
            new CreateSubscriptionRequest(student.Id, plan1!.Id, PaymentMethodPreference.Pix, 0, 10, new DateOnly(2026, 12, 10), null));
        Assert.Equal(HttpStatusCode.Created, subCreate.StatusCode);
        var sub = await subCreate.Content.ReadFromJsonAsync<SubscriptionDto>(JsonOptions);

        var subUpdate = await client.PutAsJsonAsync(
            $"/api/subscriptions/{sub!.Id}",
            new UpdateSubscriptionRequest(PlanId: plan2!.Id, PaymentMethod: PaymentMethodPreference.BoletoBolix, DueDay: 15, DiscountCents: 2000));
        Assert.Equal(HttpStatusCode.OK, subUpdate.StatusCode);
        var updatedSub = await subUpdate.Content.ReadFromJsonAsync<SubscriptionDto>(JsonOptions);
        Assert.Equal(plan2.Id, updatedSub!.PlanId);
        Assert.Equal(25000, updatedSub.AmountCents);
        Assert.Equal(23000, updatedSub.NetAmountCents);
        Assert.Equal(15, updatedSub.DueDay);
        Assert.Equal(PaymentMethodPreference.BoletoBolix, updatedSub.PaymentMethod);

        // Cancel subscription
        var subCancel = await client.PostAsJsonAsync(
            $"/api/subscriptions/{sub.Id}/cancel",
            new CancelSubscriptionRequest("Aluno solicitou cancelamento", CancelOpenInvoices: true));
        Assert.Equal(HttpStatusCode.OK, subCancel.StatusCode);
        var canceledSub = await subCancel.Content.ReadFromJsonAsync<SubscriptionDto>(JsonOptions);
        Assert.Equal("Canceled", canceledSub!.Status);

        // Editing or canceling again must return 409
        var editCanceled = await client.PutAsJsonAsync(
            $"/api/subscriptions/{sub.Id}",
            new UpdateSubscriptionRequest(DueDay: 20));
        Assert.Equal(HttpStatusCode.Conflict, editCanceled.StatusCode);
    }

    [Fact]
    public async Task StudentsAndInvoices_SearchFiltersAndPagination_ReturnsExpectedSliceAndHeaders()
    {
        var (_, token) = await SeedAdminAsync("dojo-mvp-paging");
        using var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        await client.PostAsJsonAsync("/api/students/quick", new QuickCreateStudentRequest("Alice Rocha", null, new DateOnly(1995, 1, 1), Sex.F, "alice@p.test", null, IsExempt: true));
        await client.PostAsJsonAsync("/api/students/quick", new QuickCreateStudentRequest("Bruno Lima", null, new DateOnly(1994, 1, 1), Sex.M, "bruno@p.test", null, IsExempt: false));
        var cResp = await client.PostAsJsonAsync("/api/students/quick", new QuickCreateStudentRequest("Carlos Souza", null, new DateOnly(1993, 1, 1), Sex.M, "carlos@p.test", null, IsExempt: false));
        var carlos = (await cResp.Content.ReadFromJsonAsync<QuickCreateStudentResponse>(JsonOptions))!.Student;

        // Paginate students
        var page1 = await client.GetAsync("/api/students?page=1&pageSize=2");
        Assert.Equal(HttpStatusCode.OK, page1.StatusCode);
        Assert.Equal("3", page1.Headers.GetValues("X-Total-Count").First());
        var page1Items = await page1.Content.ReadFromJsonAsync<List<StudentDetailDto>>(JsonOptions);
        Assert.Equal(2, page1Items!.Count);

        // Filter by isExempt=true
        var exemptResp = await client.GetAsync("/api/students?isExempt=true");
        var exemptItems = await exemptResp.Content.ReadFromJsonAsync<List<StudentDetailDto>>(JsonOptions);
        Assert.Single(exemptItems!);
        Assert.Equal("Alice Rocha", exemptItems![0].FullName);

        // Create two standalone invoices in different months and filter by month/year
        await client.PostAsJsonAsync("/api/invoices/standalone", new CreateStandaloneInvoiceRequest(carlos.Id, 5000, new DateOnly(2026, 11, 10), PaymentMethodPreference.Cash, "Exame Novembro"));
        await client.PostAsJsonAsync("/api/invoices/standalone", new CreateStandaloneInvoiceRequest(carlos.Id, 8000, new DateOnly(2026, 12, 10), PaymentMethodPreference.Cash, "Seminário Dezembro"));

        var decResp = await client.GetAsync("/api/invoices?month=12&year=2026&search=Seminário");
        Assert.Equal(HttpStatusCode.OK, decResp.StatusCode);
        Assert.Equal("1", decResp.Headers.GetValues("X-Total-Count").First());
        var decItems = await decResp.Content.ReadFromJsonAsync<List<InvoiceDto>>(JsonOptions);
        Assert.Single(decItems!);
        Assert.Equal("Seminário Dezembro", decItems![0].Description);
    }
}
