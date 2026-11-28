using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using DojoMaster.Domain.Entities;
using DojoMaster.Domain.Enums;
using DojoMaster.Infrastructure.Gateways;
using DojoMaster.Infrastructure.Persistence;
using DojoMaster.Services.Common;
using DojoMaster.Services.DTOs;
using DojoMaster.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace DojoMaster.Tests.Billing;

public sealed class PlansAndSubscriptionsTests : IClassFixture<ApiTestFactory>
{
    private readonly ApiTestFactory _factory;

    public PlansAndSubscriptionsTests(ApiTestFactory factory)
    {
        _factory = factory;
    }

    private async Task<(Academy Academy, User Admin)> SeedAcademyWithAdminAsync(
        string slug,
        string adminEmail,
        string password)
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
            Email = adminEmail.Trim().ToLowerInvariant(),
            PasswordHash = BCrypt.Net.BCrypt.HashPassword(password),
            Role = UserRole.Admin,
            IsActive = true
        };

        db.Academies.Add(academy);
        db.Users.Add(admin);
        await db.SaveChangesAsync();

        return (academy, admin);
    }

    private async Task<HttpClient> CreateAuthenticatedClientAsync(
        string slug,
        string identifier,
        string password)
    {
        var client = _factory.CreateClient();
        var loginResponse = await client.PostAsJsonAsync(
            "/api/auth/login",
            new LoginRequest(slug, identifier, password));
        Assert.Equal(HttpStatusCode.OK, loginResponse.StatusCode);

        var tokens = await loginResponse.Content.ReadFromJsonAsync<AuthTokenResponse>();
        Assert.NotNull(tokens);

        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", tokens.AccessToken);

        return client;
    }

    private async Task<Student> SeedStudentAsync(
        Guid academyId,
        string fullName,
        StudentStatus status = StudentStatus.Active)
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        var student = new Student
        {
            Id = Guid.NewGuid(),
            AcademyId = academyId,
            FullName = fullName,
            BirthDate = new DateOnly(1995, 5, 10),
            Sex = Sex.M,
            Email = $"{Guid.NewGuid():N}@student.test",
            Phone = "+5521999990000",
            Status = status,
            PlanType = PlanType.Mensal,
            PaymentMethod = PaymentMethodPreference.BoletoBolix,
            LgpdConsentAcceptedAtUtc = DateTime.UtcNow,
            LgpdConsentVersion = "v1.0",
            WaiverAcceptedAtUtc = DateTime.UtcNow
        };

        db.Students.Add(student);
        await db.SaveChangesAsync();

        return student;
    }

    [Fact]
    public async Task CreatePlanAndSubscription_WithBoletoBolix_GeneratesInitialInvoiceWithGatewayData()
    {
        var (academy, _) = await SeedAcademyWithAdminAsync(
            slug: "dojo-billing-bolix",
            adminEmail: "admin@billingbolix.test",
            password: "AdminPassword!123");

        var student = await SeedStudentAsync(academy.Id, "João Silva");

        using var client = await CreateAuthenticatedClientAsync(
            "dojo-billing-bolix",
            "admin@billingbolix.test",
            "AdminPassword!123");

        var planResp = await client.PostAsJsonAsync(
            "/api/plans",
            new CreatePlanRequest(
                Name: "Plano Mensal Jiu-Jitsu",
                PlanType: PlanType.Mensal,
                AmountCents: 25000,
                FinePercent: 2.0m,
                InterestPercentMonth: 1.0m));

        Assert.Equal(HttpStatusCode.Created, planResp.StatusCode);
        var plan = await planResp.Content.ReadFromJsonAsync<PlanDto>();
        Assert.NotNull(plan);
        Assert.Equal("Plano Mensal Jiu-Jitsu", plan.Name);
        Assert.Equal(25000, plan.AmountCents);

        var listPlansResp = await client.GetAsync("/api/plans");
        Assert.Equal(HttpStatusCode.OK, listPlansResp.StatusCode);
        var plans = await listPlansResp.Content.ReadFromJsonAsync<List<PlanDto>>();
        Assert.NotNull(plans);
        Assert.Contains(plans, p => p.Id == plan.Id);

        var updatePlanResp = await client.PutAsJsonAsync(
            $"/api/plans/{plan.Id}",
            new UpdatePlanRequest(
                Name: "Plano Mensal Jiu-Jitsu Atualizado",
                PlanType: PlanType.Mensal,
                AmountCents: 25000,
                FinePercent: 2.0m,
                InterestPercentMonth: 1.0m,
                IsActive: true));
        Assert.Equal(HttpStatusCode.OK, updatePlanResp.StatusCode);

        var firstDueDate = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(10));
        var subResp = await client.PostAsJsonAsync(
            "/api/subscriptions",
            new CreateSubscriptionRequest(
                StudentId: student.Id,
                PlanId: plan.Id,
                PaymentMethod: PaymentMethodPreference.BoletoBolix,
                DiscountCents: 5000,
                DueDay: 10,
                FirstDueDate: firstDueDate,
                CreditCardToken: null));

        Assert.Equal(HttpStatusCode.Created, subResp.StatusCode);
        var subscription = await subResp.Content.ReadFromJsonAsync<SubscriptionDto>();
        Assert.NotNull(subscription);
        Assert.Equal(25000, subscription.AmountCents);
        Assert.Equal(5000, subscription.DiscountCents);
        Assert.Equal(20000, subscription.NetAmountCents);
        Assert.Equal("Active", subscription.Status);
        Assert.NotNull(subscription.InitialInvoice);

        var invoice = subscription.InitialInvoice!;
        Assert.Equal(20000, invoice.AmountCents);
        Assert.Equal("Pending", invoice.Status);
        Assert.Equal(firstDueDate, invoice.DueDate);
        Assert.False(string.IsNullOrWhiteSpace(invoice.ExternalChargeId));
        Assert.False(string.IsNullOrWhiteSpace(invoice.BoletoUrl));
        Assert.False(string.IsNullOrWhiteSpace(invoice.BoletoBarcode));
        Assert.False(string.IsNullOrWhiteSpace(invoice.PixCopyPaste));

        var invoicesResp = await client.GetAsync($"/api/invoices?studentId={student.Id}");
        Assert.Equal(HttpStatusCode.OK, invoicesResp.StatusCode);
        var invoices = await invoicesResp.Content.ReadFromJsonAsync<List<InvoiceDto>>();
        Assert.NotNull(invoices);
        Assert.Single(invoices);
        Assert.Equal(invoice.Id, invoices[0].Id);
    }

    [Fact]
    public async Task UpdateStudentStatus_ToPausedOrInactive_AutoCancelsOpenPendingInvoices_AndPreservesPaidInvoices()
    {
        var (academy, _) = await SeedAcademyWithAdminAsync(
            slug: "dojo-billing-autocancel",
            adminEmail: "admin@billingautocancel.test",
            password: "AdminPassword!123");

        var studentToPause = await SeedStudentAsync(academy.Id, "Aluno Trancado");
        var studentToInactivate = await SeedStudentAsync(academy.Id, "Aluno Inativo");

        Guid pausePlanId;
        Guid pauseSubId;
        Guid pausePaidInvoiceId;
        Guid pausePending1Id;
        Guid pausePending2Id;
        string pausePending1Ext = $"chg_pause_1_{Guid.NewGuid():N}";
        string pausePending2Ext = $"chg_pause_2_{Guid.NewGuid():N}";
        string pausePaidExt = $"chg_pause_paid_{Guid.NewGuid():N}";

        Guid inactSubId;
        string inactSubExt = $"sub_inact_{Guid.NewGuid():N}";
        Guid inactPaidInvoiceId;
        Guid inactPending1Id;
        Guid inactPending2Id;
        string inactPending1Ext = $"chg_inact_1_{Guid.NewGuid():N}";
        string inactPending2Ext = $"chg_inact_2_{Guid.NewGuid():N}";
        string inactPaidExt = $"chg_inact_paid_{Guid.NewGuid():N}";

        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

            var plan = new Plan
            {
                Id = Guid.NewGuid(),
                AcademyId = academy.Id,
                Name = "Plano Mensal Padrão",
                PlanType = PlanType.Mensal,
                AmountCents = 20000
            };
            pausePlanId = plan.Id;
            db.Plans.Add(plan);

            var pauseSub = new Subscription
            {
                Id = Guid.NewGuid(),
                AcademyId = academy.Id,
                StudentId = studentToPause.Id,
                PlanId = pausePlanId,
                PaymentMethod = PaymentMethodPreference.BoletoBolix,
                AmountCents = 20000,
                DiscountCents = 0,
                DueDay = 10,
                Status = SubscriptionStatus.Active
            };
            pauseSubId = pauseSub.Id;
            db.Subscriptions.Add(pauseSub);

            var pausePaid = new Invoice
            {
                Id = Guid.NewGuid(),
                AcademyId = academy.Id,
                SubscriptionId = pauseSubId,
                StudentId = studentToPause.Id,
                ExternalChargeId = pausePaidExt,
                AmountCents = 20000,
                PaidAmountCents = 20000,
                DueDate = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(-20)),
                Status = InvoiceStatus.Paid,
                PaidAtUtc = DateTime.UtcNow.AddDays(-20)
            };
            pausePaidInvoiceId = pausePaid.Id;

            var pausePending1 = new Invoice
            {
                Id = Guid.NewGuid(),
                AcademyId = academy.Id,
                SubscriptionId = pauseSubId,
                StudentId = studentToPause.Id,
                ExternalChargeId = pausePending1Ext,
                AmountCents = 20000,
                DueDate = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(10)),
                Status = InvoiceStatus.Pending
            };
            pausePending1Id = pausePending1.Id;

            var pausePending2 = new Invoice
            {
                Id = Guid.NewGuid(),
                AcademyId = academy.Id,
                SubscriptionId = pauseSubId,
                StudentId = studentToPause.Id,
                ExternalChargeId = pausePending2Ext,
                AmountCents = 20000,
                DueDate = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(40)),
                Status = InvoiceStatus.Pending
            };
            pausePending2Id = pausePending2.Id;

            var inactSub = new Subscription
            {
                Id = Guid.NewGuid(),
                AcademyId = academy.Id,
                StudentId = studentToInactivate.Id,
                PlanId = pausePlanId,
                PaymentMethod = PaymentMethodPreference.CreditCardRecurring,
                ExternalSubscriptionId = inactSubExt,
                AmountCents = 20000,
                DiscountCents = 0,
                DueDay = 15,
                Status = SubscriptionStatus.Active
            };
            inactSubId = inactSub.Id;
            db.Subscriptions.Add(inactSub);

            var inactPaid = new Invoice
            {
                Id = Guid.NewGuid(),
                AcademyId = academy.Id,
                SubscriptionId = inactSubId,
                StudentId = studentToInactivate.Id,
                ExternalChargeId = inactPaidExt,
                AmountCents = 20000,
                PaidAmountCents = 20000,
                DueDate = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(-25)),
                Status = InvoiceStatus.Paid,
                PaidAtUtc = DateTime.UtcNow.AddDays(-25)
            };
            inactPaidInvoiceId = inactPaid.Id;

            var inactPending1 = new Invoice
            {
                Id = Guid.NewGuid(),
                AcademyId = academy.Id,
                SubscriptionId = inactSubId,
                StudentId = studentToInactivate.Id,
                ExternalChargeId = inactPending1Ext,
                AmountCents = 20000,
                DueDate = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(5)),
                Status = InvoiceStatus.Pending
            };
            inactPending1Id = inactPending1.Id;

            var inactPending2 = new Invoice
            {
                Id = Guid.NewGuid(),
                AcademyId = academy.Id,
                SubscriptionId = inactSubId,
                StudentId = studentToInactivate.Id,
                ExternalChargeId = inactPending2Ext,
                AmountCents = 20000,
                DueDate = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(35)),
                Status = InvoiceStatus.Pending
            };
            inactPending2Id = inactPending2.Id;

            db.Invoices.AddRange(pausePaid, pausePending1, pausePending2, inactPaid, inactPending1, inactPending2);
            await db.SaveChangesAsync();
        }

        using var client = await CreateAuthenticatedClientAsync(
            "dojo-billing-autocancel",
            "admin@billingautocancel.test",
            "AdminPassword!123");

        var pauseResp = await client.PatchAsJsonAsync(
            $"/api/students/{studentToPause.Id}/status",
            new UpdateStudentStatusRequest("Paused"));
        Assert.Equal(HttpStatusCode.OK, pauseResp.StatusCode);

        var inactResp = await client.PatchAsJsonAsync(
            $"/api/students/{studentToInactivate.Id}/status",
            new UpdateStudentStatusRequest("Inactive"));
        Assert.Equal(HttpStatusCode.OK, inactResp.StatusCode);

        var fakeGateway = _factory.Services.GetRequiredService<FakePaymentGateway>();
        Assert.Contains(pausePending1Ext, fakeGateway.CanceledChargeIds);
        Assert.Contains(pausePending2Ext, fakeGateway.CanceledChargeIds);
        Assert.DoesNotContain(pausePaidExt, fakeGateway.CanceledChargeIds);

        Assert.Contains(inactPending1Ext, fakeGateway.CanceledChargeIds);
        Assert.Contains(inactPending2Ext, fakeGateway.CanceledChargeIds);
        Assert.DoesNotContain(inactPaidExt, fakeGateway.CanceledChargeIds);
        Assert.Contains(inactSubExt, fakeGateway.CanceledSubscriptionIds);

        using var verifyScope = _factory.Services.CreateScope();
        var verifyDb = verifyScope.ServiceProvider.GetRequiredService<AppDbContext>();

        var verifyPauseSub = await verifyDb.Subscriptions.IgnoreQueryFilters().SingleAsync(s => s.Id == pauseSubId);
        Assert.Equal(SubscriptionStatus.Paused, verifyPauseSub.Status);

        var verifyInactSub = await verifyDb.Subscriptions.IgnoreQueryFilters().SingleAsync(s => s.Id == inactSubId);
        Assert.Equal(SubscriptionStatus.Canceled, verifyInactSub.Status);

        var verifyInvoices = await verifyDb.Invoices
            .IgnoreQueryFilters()
            .Where(i =>
                i.Id == pausePaidInvoiceId || i.Id == pausePending1Id || i.Id == pausePending2Id
                || i.Id == inactPaidInvoiceId || i.Id == inactPending1Id || i.Id == inactPending2Id)
            .ToDictionaryAsync(i => i.Id);

        Assert.Equal(InvoiceStatus.Paid, verifyInvoices[pausePaidInvoiceId].Status);
        Assert.Equal(InvoiceStatus.Canceled, verifyInvoices[pausePending1Id].Status);
        Assert.Equal("Matrícula trancada/inativa", verifyInvoices[pausePending1Id].CanceledReason);
        Assert.Equal(InvoiceStatus.Canceled, verifyInvoices[pausePending2Id].Status);
        Assert.Equal("Matrícula trancada/inativa", verifyInvoices[pausePending2Id].CanceledReason);

        Assert.Equal(InvoiceStatus.Paid, verifyInvoices[inactPaidInvoiceId].Status);
        Assert.Equal(InvoiceStatus.Canceled, verifyInvoices[inactPending1Id].Status);
        Assert.Equal("Matrícula trancada/inativa", verifyInvoices[inactPending1Id].CanceledReason);
        Assert.Equal(InvoiceStatus.Canceled, verifyInvoices[inactPending2Id].Status);
        Assert.Equal("Matrícula trancada/inativa", verifyInvoices[inactPending2Id].CanceledReason);
    }

    [Fact]
    public async Task MarkInvoicePaidManually_AndWaiveInvoice_UpdateStatusProperly()
    {
        var (academy, _) = await SeedAcademyWithAdminAsync(
            slug: "dojo-billing-manual-waive",
            adminEmail: "admin@billingmanual.test",
            password: "AdminPassword!123");

        var student = await SeedStudentAsync(academy.Id, "Maria Souza");

        using var client = await CreateAuthenticatedClientAsync(
            "dojo-billing-manual-waive",
            "admin@billingmanual.test",
            "AdminPassword!123");

        var planResp = await client.PostAsJsonAsync(
            "/api/plans",
            new CreatePlanRequest("Plano Trimestral", PlanType.Trimestral, 60000));
        Assert.Equal(HttpStatusCode.Created, planResp.StatusCode);
        var plan = await planResp.Content.ReadFromJsonAsync<PlanDto>();
        Assert.NotNull(plan);

        // 1. PosCard subscription -> local Pending invoice -> pay manually
        var posSubResp = await client.PostAsJsonAsync(
            "/api/subscriptions",
            new CreateSubscriptionRequest(
                StudentId: student.Id,
                PlanId: plan.Id,
                PaymentMethod: PaymentMethodPreference.PosCard,
                DiscountCents: 0,
                DueDay: 15,
                FirstDueDate: DateOnly.FromDateTime(DateTime.UtcNow.AddDays(5)),
                CreditCardToken: null));
        Assert.Equal(HttpStatusCode.Created, posSubResp.StatusCode);
        var posSub = await posSubResp.Content.ReadFromJsonAsync<SubscriptionDto>();
        Assert.NotNull(posSub?.InitialInvoice);
        Assert.Null(posSub!.InitialInvoice!.ExternalChargeId);

        var payManualResp = await client.PostAsJsonAsync(
            $"/api/invoices/{posSub.InitialInvoice.Id}/pay-manual",
            new ManualPayInvoiceRequest("PosCard", 60000));
        Assert.Equal(HttpStatusCode.OK, payManualResp.StatusCode);
        var paidInvoice = await payManualResp.Content.ReadFromJsonAsync<InvoiceDto>();
        Assert.NotNull(paidInvoice);
        Assert.Equal("Paid", paidInvoice.Status);
        Assert.Equal("PosCard", paidInvoice.ManualPaymentMethod);
        Assert.Equal(60000, paidInvoice.PaidAmountCents);
        Assert.NotNull(paidInvoice.PaidAtUtc);

        // 2. BoletoBolix subscription -> Pending invoice with ExternalChargeId -> waive + gateway cancel
        var bolixSubResp = await client.PostAsJsonAsync(
            "/api/subscriptions",
            new CreateSubscriptionRequest(
                StudentId: student.Id,
                PlanId: plan.Id,
                PaymentMethod: PaymentMethodPreference.BoletoBolix,
                DiscountCents: 0,
                DueDay: 20,
                FirstDueDate: DateOnly.FromDateTime(DateTime.UtcNow.AddDays(15)),
                CreditCardToken: null));
        Assert.Equal(HttpStatusCode.Created, bolixSubResp.StatusCode);
        var bolixSub = await bolixSubResp.Content.ReadFromJsonAsync<SubscriptionDto>();
        Assert.NotNull(bolixSub?.InitialInvoice);
        var extChargeId = bolixSub!.InitialInvoice!.ExternalChargeId;
        Assert.False(string.IsNullOrWhiteSpace(extChargeId));

        var waiveResp = await client.PostAsJsonAsync(
            $"/api/invoices/{bolixSub.InitialInvoice.Id}/waive",
            new WaiveInvoiceRequest("Isenção por lesão"));
        Assert.Equal(HttpStatusCode.OK, waiveResp.StatusCode);
        var waivedInvoice = await waiveResp.Content.ReadFromJsonAsync<InvoiceDto>();
        Assert.NotNull(waivedInvoice);
        Assert.Equal("Waived", waivedInvoice.Status);
        Assert.Equal("Isenção por lesão", waivedInvoice.CanceledReason);

        var fakeGateway = _factory.Services.GetRequiredService<FakePaymentGateway>();
        Assert.Contains(extChargeId!, fakeGateway.CanceledChargeIds);
    }

    [Fact]
    public async Task CreateSubscription_ForAnonymizedStudent_Returns409AlreadyAnonymized()
    {
        var (academy, _) = await SeedAcademyWithAdminAsync(
            slug: "dojo-billing-anon",
            adminEmail: "admin@billinganon.test",
            password: "AdminPassword!123");

        var anonStudent = await SeedStudentAsync(
            academy.Id,
            "Titular Anonimizado",
            StudentStatus.Anonymized);

        using var client = await CreateAuthenticatedClientAsync(
            "dojo-billing-anon",
            "admin@billinganon.test",
            "AdminPassword!123");

        var planResp = await client.PostAsJsonAsync(
            "/api/plans",
            new CreatePlanRequest("Plano Anual", PlanType.Anual, 180000));
        Assert.Equal(HttpStatusCode.Created, planResp.StatusCode);
        var plan = await planResp.Content.ReadFromJsonAsync<PlanDto>();
        Assert.NotNull(plan);

        var subResp = await client.PostAsJsonAsync(
            "/api/subscriptions",
            new CreateSubscriptionRequest(
                StudentId: anonStudent.Id,
                PlanId: plan.Id,
                PaymentMethod: PaymentMethodPreference.Pix,
                DiscountCents: 0,
                DueDay: 10,
                FirstDueDate: DateOnly.FromDateTime(DateTime.UtcNow.AddDays(5)),
                CreditCardToken: null));

        Assert.Equal(HttpStatusCode.Conflict, subResp.StatusCode);
        var error = await subResp.Content.ReadFromJsonAsync<ApiError>();
        Assert.NotNull(error);
        Assert.Equal("ALREADY_ANONYMIZED", error.ErrorCode);
    }
}
