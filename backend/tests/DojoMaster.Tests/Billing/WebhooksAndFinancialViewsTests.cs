using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using DojoMaster.Domain.Entities;
using DojoMaster.Domain.Enums;
using DojoMaster.Infrastructure.Gateways;
using DojoMaster.Infrastructure.Persistence;
using DojoMaster.Services.Abstractions;
using DojoMaster.Services.Common;
using DojoMaster.Services.DTOs;
using DojoMaster.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Xunit;

namespace DojoMaster.Tests.Billing;

public sealed class WebhooksAndFinancialViewsTests : IClassFixture<ApiTestFactory>
{
    private const string DevWebhookToken = "dev-asaas-webhook-token";
    private readonly ApiTestFactory _factory;

    public WebhooksAndFinancialViewsTests(ApiTestFactory factory)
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

    private async Task<(Student Student, Invoice Invoice)> SeedStudentWithInvoiceAsync(
        Guid academyId,
        string fullName,
        int amountCents,
        string externalChargeId,
        InvoiceStatus status = InvoiceStatus.Pending,
        DateOnly? dueDate = null)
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
            Status = StudentStatus.Active,
            PlanType = PlanType.Mensal,
            PaymentMethod = PaymentMethodPreference.BoletoBolix,
            LgpdConsentAcceptedAtUtc = DateTime.UtcNow,
            LgpdConsentVersion = "v1.0",
            WaiverAcceptedAtUtc = DateTime.UtcNow
        };

        var invoice = new Invoice
        {
            Id = Guid.NewGuid(),
            AcademyId = academyId,
            StudentId = student.Id,
            ExternalChargeId = externalChargeId,
            AmountCents = amountCents,
            DueDate = dueDate ?? DateOnly.FromDateTime(DateTime.UtcNow.AddDays(5)),
            Status = status,
            BoletoUrl = $"https://sandbox.asaas.com/b/pdf/{externalChargeId}",
            BoletoBarcode = "34191.79001 01043.510047 91020.150008 1 0000020000",
            PixCopyPaste = $"000201PIX{externalChargeId}"
        };

        db.Students.Add(student);
        db.Invoices.Add(invoice);
        await db.SaveChangesAsync();

        return (student, invoice);
    }

    [Fact]
    public async Task AsaasWebhook_PaymentConfirmed_MarksInvoicePaidWithFineAndInterest_AndIsIdempotent()
    {
        var (academy, _) = await SeedAcademyWithAdminAsync(
            slug: "dojo-webhook-confirmed",
            adminEmail: "admin@webhookconfirmed.test",
            password: "AdminPassword!123");

        var externalChargeId = $"pay_confirmed_{Guid.NewGuid():N}";
        var (_, invoice) = await SeedStudentWithInvoiceAsync(
            academy.Id,
            "Lucas Ferreira",
            amountCents: 20000,
            externalChargeId: externalChargeId,
            status: InvoiceStatus.Pending);

        var eventId = $"evt_confirmed_{Guid.NewGuid():N}";
        var confirmedDate = new DateTime(2026, 11, 20, 14, 30, 0, DateTimeKind.Utc);
        var payload = new AsaasWebhookPayload(
            Id: eventId,
            Event: "PAYMENT_CONFIRMED",
            Payment: new AsaasWebhookPayment(
                Id: externalChargeId,
                Value: 204.50m,
                NetValue: 201.00m,
                Status: "CONFIRMED",
                PaymentDate: confirmedDate,
                ConfirmedDate: confirmedDate));

        using var client = _factory.CreateClient();
        using var firstReq = new HttpRequestMessage(HttpMethod.Post, "/api/webhooks/asaas")
        {
            Content = JsonContent.Create(payload)
        };
        firstReq.Headers.Add("asaas-access-token", DevWebhookToken);

        var firstResp = await client.SendAsync(firstReq);
        Assert.Equal(HttpStatusCode.OK, firstResp.StatusCode);

        var firstResult = await firstResp.Content.ReadFromJsonAsync<WebhookProcessResult>();
        Assert.NotNull(firstResult);
        Assert.False(firstResult.AlreadyProcessed);
        Assert.Equal("Paid", firstResult.UpdatedInvoiceStatus);

        using (var verifyScope = _factory.Services.CreateScope())
        {
            var db = verifyScope.ServiceProvider.GetRequiredService<AppDbContext>();
            var dbInvoice = await db.Invoices.IgnoreQueryFilters().SingleAsync(i => i.Id == invoice.Id);
            Assert.Equal(InvoiceStatus.Paid, dbInvoice.Status);
            Assert.Equal(20000, dbInvoice.AmountCents);
            Assert.Equal(20450, dbInvoice.PaidAmountCents);
            Assert.NotNull(dbInvoice.PaidAtUtc);

            var eventCount = await db.WebhookEvents.CountAsync(
                e => e.Provider == "Asaas" && e.ExternalEventId == eventId);
            Assert.Equal(1, eventCount);
        }

        // Resend exact same event ID -> idempotent 200 OK, AlreadyProcessed == true, zero duplicate writes
        using var secondReq = new HttpRequestMessage(HttpMethod.Post, "/api/webhooks/asaas")
        {
            Content = JsonContent.Create(payload)
        };
        secondReq.Headers.Add("asaas-access-token", DevWebhookToken);

        var secondResp = await client.SendAsync(secondReq);
        Assert.Equal(HttpStatusCode.OK, secondResp.StatusCode);

        var secondResult = await secondResp.Content.ReadFromJsonAsync<WebhookProcessResult>();
        Assert.NotNull(secondResult);
        Assert.True(secondResult.AlreadyProcessed);

        using (var verifyScope2 = _factory.Services.CreateScope())
        {
            var db = verifyScope2.ServiceProvider.GetRequiredService<AppDbContext>();
            var eventCount = await db.WebhookEvents.CountAsync(
                e => e.Provider == "Asaas" && e.ExternalEventId == eventId);
            Assert.Equal(1, eventCount);
        }
    }

    [Fact]
    public async Task AsaasWebhook_WithInvalidToken_Returns401Unauthorized()
    {
        var payload = new AsaasWebhookPayload(
            Id: $"evt_invalid_{Guid.NewGuid():N}",
            Event: "PAYMENT_CONFIRMED",
            Payment: new AsaasWebhookPayment(
                Id: "pay_any",
                Value: 100.00m,
                NetValue: 98.00m,
                Status: "CONFIRMED",
                PaymentDate: DateTime.UtcNow,
                ConfirmedDate: DateTime.UtcNow));

        using var client = _factory.CreateClient();

        // Missing token
        var missingResp = await client.PostAsJsonAsync("/api/webhooks/asaas", payload);
        Assert.Equal(HttpStatusCode.Unauthorized, missingResp.StatusCode);
        var missingError = await missingResp.Content.ReadFromJsonAsync<ApiError>();
        Assert.NotNull(missingError);
        Assert.Equal("INVALID_WEBHOOK_TOKEN", missingError.ErrorCode);

        // Wrong token
        using var wrongReq = new HttpRequestMessage(HttpMethod.Post, "/api/webhooks/asaas")
        {
            Content = JsonContent.Create(payload)
        };
        wrongReq.Headers.Add("asaas-access-token", "wrong-secret-token");

        var wrongResp = await client.SendAsync(wrongReq);
        Assert.Equal(HttpStatusCode.Unauthorized, wrongResp.StatusCode);
        var wrongError = await wrongResp.Content.ReadFromJsonAsync<ApiError>();
        Assert.NotNull(wrongError);
        Assert.Equal("INVALID_WEBHOOK_TOKEN", wrongError.ErrorCode);
    }

    [Fact]
    public async Task AsaasWebhook_PaymentOverdue_TransitionsPendingInvoiceToOverdue()
    {
        var (academy, _) = await SeedAcademyWithAdminAsync(
            slug: "dojo-webhook-overdue",
            adminEmail: "admin@webhookoverdue.test",
            password: "AdminPassword!123");

        var externalChargeId = $"pay_overdue_{Guid.NewGuid():N}";
        var (_, invoice) = await SeedStudentWithInvoiceAsync(
            academy.Id,
            "Rafael Mendes",
            amountCents: 18000,
            externalChargeId: externalChargeId,
            status: InvoiceStatus.Pending);

        var payload = new AsaasWebhookPayload(
            Id: $"evt_overdue_{Guid.NewGuid():N}",
            Event: "PAYMENT_OVERDUE",
            Payment: new AsaasWebhookPayment(
                Id: externalChargeId,
                Value: 180.00m,
                NetValue: null,
                Status: "OVERDUE",
                PaymentDate: null,
                ConfirmedDate: null));

        using var client = _factory.CreateClient();
        using var req = new HttpRequestMessage(HttpMethod.Post, "/api/webhooks/asaas")
        {
            Content = JsonContent.Create(payload)
        };
        req.Headers.Add("asaas-access-token", DevWebhookToken);

        var resp = await client.SendAsync(req);
        Assert.Equal(HttpStatusCode.OK, resp.StatusCode);

        var result = await resp.Content.ReadFromJsonAsync<WebhookProcessResult>();
        Assert.NotNull(result);
        Assert.False(result.AlreadyProcessed);
        Assert.Equal("Overdue", result.UpdatedInvoiceStatus);

        using var verifyScope = _factory.Services.CreateScope();
        var db = verifyScope.ServiceProvider.GetRequiredService<AppDbContext>();
        var dbInvoice = await db.Invoices.IgnoreQueryFilters().SingleAsync(i => i.Id == invoice.Id);
        Assert.Equal(InvoiceStatus.Overdue, dbInvoice.Status);
    }

    [Fact]
    public async Task GetMyProfiles_AndTeacherStudents_IncludeAccurateFinancialStatusAndOpenInvoices()
    {
        const string slug = "dojo-financial-views";
        var (academy, _) = await SeedAcademyWithAdminAsync(
            slug: slug,
            adminEmail: "admin@finviews.test",
            password: "AdminPassword!123");

        using var adminClient = await CreateAuthenticatedClientAsync(
            slug,
            "admin@finviews.test",
            "AdminPassword!123");

        // Create assigned teacher & unassigned teacher
        var assignedResp = await adminClient.PostAsJsonAsync(
            "/api/teachers",
            new CreateTeacherRequest("Sensei Atribuido", "assigned@finviews.test", null, null, "Teacher!123", []));
        Assert.Equal(HttpStatusCode.Created, assignedResp.StatusCode);
        var assignedTeacher = await assignedResp.Content.ReadFromJsonAsync<TeacherDto>();
        Assert.NotNull(assignedTeacher);

        var unassignedResp = await adminClient.PostAsJsonAsync(
            "/api/teachers",
            new CreateTeacherRequest("Sensei Nao Atribuido", "unassigned@finviews.test", null, null, "Teacher!123", []));
        Assert.Equal(HttpStatusCode.Created, unassignedResp.StatusCode);
        var unassignedTeacher = await unassignedResp.Content.ReadFromJsonAsync<TeacherDto>();
        Assert.NotNull(unassignedTeacher);

        // Enroll Guardian (self) + Minor Dependent, both assigned to assignedTeacher
        var guardianInput = new GuardianInput(
            FullName: "Carlos Responsavel",
            Rg: "12345678",
            Cpf: "11122233344",
            Email: "carlos@finviews.test",
            PhoneWhatsapp: "+5521988887777",
            Password: "FamilyPassword!123");

        var selfReq = new EnrollStudentRequest(
            FullName: "Carlos Responsavel",
            Cpf: "11122233344",
            BirthDate: new DateOnly(1988, 3, 15),
            Sex: Sex.M,
            AvatarUrl: null,
            AddressJson: null,
            Email: "carlos@finviews.test",
            Phone: "+5521988887777",
            Password: "FamilyPassword!123",
            EnrollmentDate: DateOnly.FromDateTime(DateTime.UtcNow),
            PlanType: PlanType.Mensal,
            PaymentMethod: PaymentMethodPreference.BoletoBolix,
            ModalityIds: null,
            OtherModalityName: null,
            TeacherIds: [assignedTeacher.Id],
            Guardian: null,
            Parq: new ParqInput(false, false, false, false, false, false, false, false, "RJ"),
            LegacyPaperSigned: false,
            WaiverAccepted: true,
            WaiverStudentSignatureBase64: null,
            WaiverGuardianSignatureBase64: null,
            LgpdConsentAccepted: true,
            LgpdConsentVersion: "v1.0");

        var selfEnrollResp = await adminClient.PostAsJsonAsync("/api/students", selfReq);
        Assert.Equal(HttpStatusCode.Created, selfEnrollResp.StatusCode);
        var selfStudent = await selfEnrollResp.Content.ReadFromJsonAsync<StudentDetailDto>();
        Assert.NotNull(selfStudent);

        var childReq = selfReq with
        {
            FullName = "Pedro Dependente",
            Cpf = null,
            BirthDate = new DateOnly(2016, 8, 20),
            Email = null,
            Password = null,
            Guardian = guardianInput
        };

        var childEnrollResp = await adminClient.PostAsJsonAsync("/api/students", childReq);
        Assert.Equal(HttpStatusCode.Created, childEnrollResp.StatusCode);
        var childStudent = await childEnrollResp.Content.ReadFromJsonAsync<StudentDetailDto>();
        Assert.NotNull(childStudent);

        // Seed invoices:
        // - Carlos (self): 1 Paid invoice -> UpToDate (IsUpToDate = true, OpenInvoices = 0)
        // - Pedro (dependent): 1 Paid (older) + 1 Overdue (open boleto/Pix) -> Overdue (IsUpToDate = false, OverdueInvoicesCount = 1, OpenInvoicesCount = 1)
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

            db.Invoices.AddRange(
                new Invoice
                {
                    AcademyId = academy.Id,
                    StudentId = selfStudent.Id,
                    ExternalChargeId = $"chg_self_paid_{Guid.NewGuid():N}",
                    AmountCents = 22000,
                    PaidAmountCents = 22000,
                    DueDate = today.AddDays(-10),
                    Status = InvoiceStatus.Paid,
                    PaidAtUtc = DateTime.UtcNow.AddDays(-10)
                },
                new Invoice
                {
                    AcademyId = academy.Id,
                    StudentId = childStudent.Id,
                    ExternalChargeId = $"chg_child_paid_{Guid.NewGuid():N}",
                    AmountCents = 15000,
                    PaidAmountCents = 15000,
                    DueDate = today.AddDays(-35),
                    Status = InvoiceStatus.Paid,
                    PaidAtUtc = DateTime.UtcNow.AddDays(-35)
                },
                new Invoice
                {
                    AcademyId = academy.Id,
                    StudentId = childStudent.Id,
                    ExternalChargeId = $"chg_child_overdue_{Guid.NewGuid():N}",
                    AmountCents = 15000,
                    DueDate = today.AddDays(-3),
                    Status = InvoiceStatus.Overdue,
                    BoletoUrl = "https://sandbox.asaas.com/b/pdf/child-overdue",
                    BoletoBarcode = "34191.00000 00000.000000 00000.000000 1 0000015000",
                    PixCopyPaste = "000201PIXCHILDOVERDUE"
                });

            await db.SaveChangesAsync();
        }

        // 1. Guardian calls GET /api/me/profiles -> sees self + dependent with financial history & open boletos
        using var guardianClient = await CreateAuthenticatedClientAsync(
            slug,
            "carlos@finviews.test",
            "FamilyPassword!123");

        var profilesResp = await guardianClient.GetAsync("/api/me/profiles");
        Assert.Equal(HttpStatusCode.OK, profilesResp.StatusCode);
        var profiles = await profilesResp.Content.ReadFromJsonAsync<List<StudentDetailDto>>();
        Assert.NotNull(profiles);
        Assert.Equal(2, profiles.Count);

        var selfProfile = Assert.Single(profiles, p => p.Id == selfStudent.Id);
        Assert.NotNull(selfProfile.FinancialSummary);
        Assert.True(selfProfile.FinancialSummary.IsUpToDate);
        Assert.Equal(0, selfProfile.FinancialSummary.OpenInvoicesCount);
        Assert.Equal(0, selfProfile.FinancialSummary.OverdueInvoicesCount);
        Assert.NotNull(selfProfile.Invoices);
        Assert.Single(selfProfile.Invoices);

        var childProfile = Assert.Single(profiles, p => p.Id == childStudent.Id);
        Assert.NotNull(childProfile.FinancialSummary);
        Assert.False(childProfile.FinancialSummary.IsUpToDate);
        Assert.Equal(1, childProfile.FinancialSummary.OpenInvoicesCount);
        Assert.Equal(1, childProfile.FinancialSummary.OverdueInvoicesCount);
        var childOpenBoleto = Assert.Single(childProfile.FinancialSummary.OpenInvoices);
        Assert.Equal("Overdue", childOpenBoleto.Status);
        Assert.Equal("https://sandbox.asaas.com/b/pdf/child-overdue", childOpenBoleto.BoletoUrl);
        Assert.Equal("000201PIXCHILDOVERDUE", childOpenBoleto.PixCopyPaste);
        Assert.NotNull(childProfile.Invoices);
        Assert.Equal(2, childProfile.Invoices.Count);
        Assert.True(childProfile.Invoices[0].DueDate >= childProfile.Invoices[1].DueDate);

        // 2. GET /api/students/{id} includes FinancialSummary
        var detailResp = await guardianClient.GetAsync($"/api/students/{childStudent.Id}");
        Assert.Equal(HttpStatusCode.OK, detailResp.StatusCode);
        var detail = await detailResp.Content.ReadFromJsonAsync<StudentDetailDto>();
        Assert.NotNull(detail?.FinancialSummary);
        Assert.False(detail!.FinancialSummary!.IsUpToDate);
        Assert.Equal(1, detail.FinancialSummary.OverdueInvoicesCount);

        // 3. Assigned Teacher calls GET /api/teacher/students?financialStatus=Overdue
        using var assignedTeacherClient = await CreateAuthenticatedClientAsync(
            slug,
            "assigned@finviews.test",
            "Teacher!123");

        var overdueResp = await assignedTeacherClient.GetAsync("/api/teacher/students?financialStatus=Overdue");
        Assert.Equal(HttpStatusCode.OK, overdueResp.StatusCode);
        var overdueStudents = await overdueResp.Content.ReadFromJsonAsync<List<StudentDetailDto>>();
        Assert.NotNull(overdueStudents);
        var overdueStudent = Assert.Single(overdueStudents);
        Assert.Equal(childStudent.Id, overdueStudent.Id);
        Assert.False(overdueStudent.IsUpToDate);
        Assert.Equal(1, overdueStudent.OpenInvoicesCount);
        Assert.Equal(1, overdueStudent.OverdueInvoicesCount);
        Assert.NotNull(overdueStudent.OpenInvoices);
        Assert.Single(overdueStudent.OpenInvoices);

        var upToDateResp = await assignedTeacherClient.GetAsync("/api/teacher/students?financialStatus=UpToDate");
        Assert.Equal(HttpStatusCode.OK, upToDateResp.StatusCode);
        var upToDateStudents = await upToDateResp.Content.ReadFromJsonAsync<List<StudentDetailDto>>();
        Assert.NotNull(upToDateStudents);
        var upToDateStudent = Assert.Single(upToDateStudents);
        Assert.Equal(selfStudent.Id, upToDateStudent.Id);
        Assert.True(upToDateStudent.IsUpToDate);
        Assert.Equal(0, upToDateStudent.OpenInvoicesCount);
        Assert.Equal(0, upToDateStudent.OverdueInvoicesCount);

        // 4. Unassigned Teacher still gets 403 on student detail and sees empty list
        using var unassignedTeacherClient = await CreateAuthenticatedClientAsync(
            slug,
            "unassigned@finviews.test",
            "Teacher!123");

        var forbiddenResp = await unassignedTeacherClient.GetAsync($"/api/students/{childStudent.Id}");
        Assert.Equal(HttpStatusCode.Forbidden, forbiddenResp.StatusCode);
    }

    [Fact]
    public async Task AsaasPaymentGateway_SerializesBoletoChargeRequestAndParsesResponse()
    {
        var recordedRequests = new List<(HttpMethod Method, string Path, string? AccessToken, string? Body)>();

        var handler = new StubHttpMessageHandler(async (request, ct) =>
        {
            var token = request.Headers.TryGetValues("access_token", out var values)
                ? values.FirstOrDefault()
                : null;
            var body = request.Content is null
                ? null
                : await request.Content.ReadAsStringAsync(ct);

            var path = request.RequestUri?.AbsolutePath ?? string.Empty;
            recordedRequests.Add((request.Method, path, token, body));

            if (request.Method == HttpMethod.Post && path.EndsWith("/customers", StringComparison.OrdinalIgnoreCase))
            {
                return JsonResponse("""{"id":"cus_000005113026"}""");
            }

            if (request.Method == HttpMethod.Post && path.EndsWith("/payments", StringComparison.OrdinalIgnoreCase))
            {
                return JsonResponse("""
                {
                  "id": "pay_080225913252",
                  "bankSlipUrl": "https://sandbox.asaas.com/b/pdf/080225913252",
                  "invoiceUrl": "https://sandbox.asaas.com/i/080225913252"
                }
                """);
            }

            if (request.Method == HttpMethod.Get && path.EndsWith("/payments/pay_080225913252/pixQrCode", StringComparison.OrdinalIgnoreCase))
            {
                return JsonResponse("""
                {
                  "encodedImage": "base64img",
                  "payload": "00020101021226820014br.gov.bcb.pix2560pix.asaas.com/qr/080225913252"
                }
                """);
            }

            if (request.Method == HttpMethod.Get && path.EndsWith("/payments/pay_080225913252/identificationField", StringComparison.OrdinalIgnoreCase))
            {
                return JsonResponse("""
                {
                  "identificationField": "23793.38128 60083.013528 56000.063307 1 89840000025000"
                }
                """);
            }

            return new HttpResponseMessage(HttpStatusCode.NotFound);
        });

        using var httpClient = new HttpClient(handler);
        var options = Options.Create(new AsaasOptions
        {
            ApiKey = "$aact_sandbox_test_key_123",
            BaseUrl = "https://sandbox.asaas.com/api/v3",
            WebhookAccessToken = DevWebhookToken
        });

        var gateway = new AsaasPaymentGateway(httpClient, options);

        var result = await gateway.CreateChargeAsync(new GatewayChargeRequest(
            AcademyId: Guid.NewGuid(),
            StudentId: Guid.NewGuid(),
            InvoiceId: Guid.NewGuid(),
            CustomerName: "Mariana Silva",
            CustomerCpf: "12345678901",
            CustomerEmail: "mariana@dojo.test",
            AmountCents: 25000,
            DueDate: new DateOnly(2026, 12, 10),
            PaymentMethod: PaymentMethodPreference.BoletoBolix,
            FinePercent: 2.5m,
            InterestPercentMonth: 1.2m));

        Assert.Equal("pay_080225913252", result.ExternalChargeId);
        Assert.Equal("https://sandbox.asaas.com/b/pdf/080225913252", result.BoletoUrl);
        Assert.Equal("23793.38128 60083.013528 56000.063307 1 89840000025000", result.BoletoBarcode);
        Assert.Equal("00020101021226820014br.gov.bcb.pix2560pix.asaas.com/qr/080225913252", result.PixCopyPaste);

        Assert.All(recordedRequests, r => Assert.Equal("$aact_sandbox_test_key_123", r.AccessToken));

        var paymentReq = Assert.Single(
            recordedRequests,
            r => r.Method == HttpMethod.Post && r.Path.EndsWith("/payments", StringComparison.OrdinalIgnoreCase));
        Assert.NotNull(paymentReq.Body);

        using var doc = JsonDocument.Parse(paymentReq.Body!);
        var root = doc.RootElement;
        Assert.Equal("cus_000005113026", root.GetProperty("customer").GetString());
        Assert.Equal("BOLETO", root.GetProperty("billingType").GetString());
        Assert.Equal(250.00m, root.GetProperty("value").GetDecimal());
        Assert.Equal("2026-12-10", root.GetProperty("dueDate").GetString());
        Assert.Equal(2.5m, root.GetProperty("fine").GetProperty("value").GetDecimal());
        Assert.Equal(1.2m, root.GetProperty("interest").GetProperty("value").GetDecimal());
    }

    [Fact]
    public async Task Task1Cleanups_PreservePlanFineInterest_RejectInactivePlan_AndCancelPausedSubscriptionOnInactive()
    {
        const string slug = "dojo-task1-cleanups";
        var (academy, _) = await SeedAcademyWithAdminAsync(
            slug: slug,
            adminEmail: "admin@cleanups.test",
            password: "AdminPassword!123");

        using var client = await CreateAuthenticatedClientAsync(
            slug,
            "admin@cleanups.test",
            "AdminPassword!123");

        // 1. PlanService.UpdateAsync preserves FinePercent & InterestPercentMonth when null
        var createPlanResp = await client.PostAsJsonAsync(
            "/api/plans",
            new CreatePlanRequest("Plano Custom", PlanType.Mensal, 30000, FinePercent: 3.5m, InterestPercentMonth: 1.5m));
        Assert.Equal(HttpStatusCode.Created, createPlanResp.StatusCode);
        var plan = await createPlanResp.Content.ReadFromJsonAsync<PlanDto>();
        Assert.NotNull(plan);

        var updatePlanResp = await client.PutAsJsonAsync(
            $"/api/plans/{plan.Id}",
            new UpdatePlanRequest("Plano Custom Editado", PlanType.Mensal, 32000, FinePercent: null, InterestPercentMonth: null, IsActive: false));
        Assert.Equal(HttpStatusCode.OK, updatePlanResp.StatusCode);
        var updatedPlan = await updatePlanResp.Content.ReadFromJsonAsync<PlanDto>();
        Assert.NotNull(updatedPlan);
        Assert.Equal(3.5m, updatedPlan.FinePercent);
        Assert.Equal(1.5m, updatedPlan.InterestPercentMonth);
        Assert.False(updatedPlan.IsActive);

        // 2. SubscriptionService.CreateAsync rejects inactive plan with 400 INVALID_REQUEST
        var (student, _) = await SeedStudentWithInvoiceAsync(
            academy.Id,
            "Aluno Cleanup",
            amountCents: 32000,
            externalChargeId: $"chg_cleanup_{Guid.NewGuid():N}",
            status: InvoiceStatus.Paid);

        var inactiveSubResp = await client.PostAsJsonAsync(
            "/api/subscriptions",
            new CreateSubscriptionRequest(
                StudentId: student.Id,
                PlanId: plan.Id,
                PaymentMethod: PaymentMethodPreference.Pix,
                DiscountCents: 0,
                DueDay: 10,
                FirstDueDate: DateOnly.FromDateTime(DateTime.UtcNow.AddDays(5)),
                CreditCardToken: null));
        Assert.Equal(HttpStatusCode.BadRequest, inactiveSubResp.StatusCode);
        var inactiveErr = await inactiveSubResp.Content.ReadFromJsonAsync<ApiError>();
        Assert.NotNull(inactiveErr);
        Assert.Equal("INVALID_REQUEST", inactiveErr.ErrorCode);

        // 3. StudentService.UpdateStudentStatusAsync to Inactive cancels Paused subscriptions too
        Guid pausedSubId;
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var pausedSub = new Subscription
            {
                Id = Guid.NewGuid(),
                AcademyId = academy.Id,
                StudentId = student.Id,
                PlanId = plan.Id,
                PaymentMethod = PaymentMethodPreference.CreditCardRecurring,
                ExternalSubscriptionId = $"sub_paused_{Guid.NewGuid():N}",
                AmountCents = 32000,
                DiscountCents = 0,
                DueDay = 10,
                Status = SubscriptionStatus.Paused
            };
            pausedSubId = pausedSub.Id;
            db.Subscriptions.Add(pausedSub);
            await db.SaveChangesAsync();
        }

        var inactivateResp = await client.PatchAsJsonAsync(
            $"/api/students/{student.Id}/status",
            new UpdateStudentStatusRequest("Inactive"));
        Assert.Equal(HttpStatusCode.OK, inactivateResp.StatusCode);

        using (var verifyScope = _factory.Services.CreateScope())
        {
            var db = verifyScope.ServiceProvider.GetRequiredService<AppDbContext>();
            var verifySub = await db.Subscriptions.IgnoreQueryFilters().SingleAsync(s => s.Id == pausedSubId);
            Assert.Equal(SubscriptionStatus.Canceled, verifySub.Status);
        }
    }

    [Fact]
    public async Task AsaasWebhook_PaymentDeleted_DoesNotOverwriteWaivedOrPaidInvoices()
    {
        var (academy, _) = await SeedAcademyWithAdminAsync(
            slug: "dojo-webhook-non-destructive",
            adminEmail: "admin@webhooknondestructive.test",
            password: "AdminPassword!123");

        var waivedChargeId = $"pay_waived_{Guid.NewGuid():N}";
        var (_, waivedInvoice) = await SeedStudentWithInvoiceAsync(
            academy.Id,
            "Aluno Isento",
            amountCents: 20000,
            externalChargeId: waivedChargeId,
            status: InvoiceStatus.Waived);

        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var dbWaived = await db.Invoices.IgnoreQueryFilters().SingleAsync(i => i.Id == waivedInvoice.Id);
            dbWaived.CanceledReason = "Bolsa atleta";
            await db.SaveChangesAsync();
        }

        var paidChargeId = $"pay_paid_{Guid.NewGuid():N}";
        var (_, paidInvoice) = await SeedStudentWithInvoiceAsync(
            academy.Id,
            "Aluno Pago",
            amountCents: 20000,
            externalChargeId: paidChargeId,
            status: InvoiceStatus.Paid);

        using var client = _factory.CreateClient();

        // Send PAYMENT_DELETED for Waived invoice -> must remain Waived with original reason
        using var waivedReq = new HttpRequestMessage(HttpMethod.Post, "/api/webhooks/asaas")
        {
            Content = JsonContent.Create(new AsaasWebhookPayload(
                Id: $"evt_del_waived_{Guid.NewGuid():N}",
                Event: "PAYMENT_DELETED",
                Payment: new AsaasWebhookPayment(waivedChargeId, 200m, null, "DELETED", null, null)))
        };
        waivedReq.Headers.Add("asaas-access-token", DevWebhookToken);
        Assert.Equal(HttpStatusCode.OK, (await client.SendAsync(waivedReq)).StatusCode);

        // Send PAYMENT_DELETED for Paid invoice -> must remain Paid
        using var paidReq = new HttpRequestMessage(HttpMethod.Post, "/api/webhooks/asaas")
        {
            Content = JsonContent.Create(new AsaasWebhookPayload(
                Id: $"evt_del_paid_{Guid.NewGuid():N}",
                Event: "PAYMENT_DELETED",
                Payment: new AsaasWebhookPayment(paidChargeId, 200m, null, "DELETED", null, null)))
        };
        paidReq.Headers.Add("asaas-access-token", DevWebhookToken);
        Assert.Equal(HttpStatusCode.OK, (await client.SendAsync(paidReq)).StatusCode);

        using var verifyScope = _factory.Services.CreateScope();
        var verifyDb = verifyScope.ServiceProvider.GetRequiredService<AppDbContext>();

        var verifyWaived = await verifyDb.Invoices.IgnoreQueryFilters().SingleAsync(i => i.Id == waivedInvoice.Id);
        Assert.Equal(InvoiceStatus.Waived, verifyWaived.Status);
        Assert.Equal("Bolsa atleta", verifyWaived.CanceledReason);

        var verifyPaid = await verifyDb.Invoices.IgnoreQueryFilters().SingleAsync(i => i.Id == paidInvoice.Id);
        Assert.Equal(InvoiceStatus.Paid, verifyPaid.Status);
    }

    [Fact]
    public async Task TeacherGetStudentById_HidesPaidHistory_AndSubscriptionGuardsRejectInactiveAndMissingCardToken()
    {
        const string slug = "dojo-teacher-rbac-sub-guards";
        var (academy, _) = await SeedAcademyWithAdminAsync(
            slug: slug,
            adminEmail: "admin@teacherrbac.test",
            password: "AdminPassword!123");

        using var adminClient = await CreateAuthenticatedClientAsync(
            slug,
            "admin@teacherrbac.test",
            "AdminPassword!123");

        var teacherResp = await adminClient.PostAsJsonAsync(
            "/api/teachers",
            new CreateTeacherRequest("Sensei RBAC", "teacher@teacherrbac.test", null, null, "Teacher!123", []));
        Assert.Equal(HttpStatusCode.Created, teacherResp.StatusCode);
        var teacher = await teacherResp.Content.ReadFromJsonAsync<TeacherDto>();
        Assert.NotNull(teacher);

        var planResp = await adminClient.PostAsJsonAsync(
            "/api/plans",
            new CreatePlanRequest("Plano Padrao", PlanType.Mensal, 25000, FinePercent: 2m, InterestPercentMonth: 1m));
        Assert.Equal(HttpStatusCode.Created, planResp.StatusCode);
        var plan = await planResp.Content.ReadFromJsonAsync<PlanDto>();
        Assert.NotNull(plan);

        var enrollResp = await adminClient.PostAsJsonAsync(
            "/api/students",
            new EnrollStudentRequest(
                FullName: "Aluno RBAC",
                Cpf: "55544433322",
                BirthDate: new DateOnly(1995, 5, 5),
                Sex: Sex.M,
                AvatarUrl: null,
                AddressJson: null,
                Email: "alunorbac@teacherrbac.test",
                Phone: "+5521977778888",
                Password: "Student!123",
                EnrollmentDate: DateOnly.FromDateTime(DateTime.UtcNow),
                PlanType: PlanType.Mensal,
                PaymentMethod: PaymentMethodPreference.Pix,
                ModalityIds: null,
                OtherModalityName: null,
                TeacherIds: [teacher.Id],
                Guardian: null,
                Parq: new ParqInput(false, false, false, false, false, false, false, false, "RJ"),
                LegacyPaperSigned: false,
                WaiverAccepted: true,
                WaiverStudentSignatureBase64: null,
                WaiverGuardianSignatureBase64: null,
                LgpdConsentAccepted: true,
                LgpdConsentVersion: "v1.0"));
        Assert.Equal(HttpStatusCode.Created, enrollResp.StatusCode);
        var student = await enrollResp.Content.ReadFromJsonAsync<StudentDetailDto>();
        Assert.NotNull(student);

        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var today = DateOnly.FromDateTime(DateTime.UtcNow);
            db.Invoices.AddRange(
                new Invoice
                {
                    AcademyId = academy.Id,
                    StudentId = student.Id,
                    AmountCents = 25000,
                    PaidAmountCents = 25000,
                    DueDate = today.AddDays(-30),
                    Status = InvoiceStatus.Paid,
                    PaidAtUtc = DateTime.UtcNow.AddDays(-30)
                },
                new Invoice
                {
                    AcademyId = academy.Id,
                    StudentId = student.Id,
                    AmountCents = 25000,
                    DueDate = today.AddDays(5),
                    Status = InvoiceStatus.Pending
                });
            await db.SaveChangesAsync();
        }

        // 1. Teacher calling GET /api/students/{id} receives open invoices summary, NOT full paid history
        using var teacherClient = await CreateAuthenticatedClientAsync(
            slug,
            "teacher@teacherrbac.test",
            "Teacher!123");

        var teacherGetResp = await teacherClient.GetAsync($"/api/students/{student.Id}");
        Assert.Equal(HttpStatusCode.OK, teacherGetResp.StatusCode);
        var teacherDto = await teacherGetResp.Content.ReadFromJsonAsync<StudentDetailDto>();
        Assert.NotNull(teacherDto);
        Assert.Null(teacherDto.Invoices);
        Assert.NotNull(teacherDto.OpenInvoices);
        Assert.Single(teacherDto.OpenInvoices);
        Assert.Equal("Pending", teacherDto.OpenInvoices[0].Status);

        // 2. SubscriptionService rejects CreditCardRecurring without CreditCardToken -> 400 INVALID_REQUEST
        var missingCardResp = await adminClient.PostAsJsonAsync(
            "/api/subscriptions",
            new CreateSubscriptionRequest(
                StudentId: student.Id,
                PlanId: plan.Id,
                PaymentMethod: PaymentMethodPreference.CreditCardRecurring,
                DiscountCents: 0,
                DueDay: 10,
                FirstDueDate: null,
                CreditCardToken: "   "));
        Assert.Equal(HttpStatusCode.BadRequest, missingCardResp.StatusCode);
        var missingCardErr = await missingCardResp.Content.ReadFromJsonAsync<ApiError>();
        Assert.NotNull(missingCardErr);
        Assert.Equal("INVALID_REQUEST", missingCardErr.ErrorCode);

        // 3. SubscriptionService rejects Inactive student -> 409 STUDENT_NOT_ACTIVE
        var inactivateResp = await adminClient.PatchAsJsonAsync(
            $"/api/students/{student.Id}/status",
            new UpdateStudentStatusRequest("Inactive"));
        Assert.Equal(HttpStatusCode.OK, inactivateResp.StatusCode);

        var inactiveSubResp = await adminClient.PostAsJsonAsync(
            "/api/subscriptions",
            new CreateSubscriptionRequest(
                StudentId: student.Id,
                PlanId: plan.Id,
                PaymentMethod: PaymentMethodPreference.Pix,
                DiscountCents: 0,
                DueDay: 10,
                FirstDueDate: null,
                CreditCardToken: null));
        Assert.Equal(HttpStatusCode.Conflict, inactiveSubResp.StatusCode);
        var inactiveSubErr = await inactiveSubResp.Content.ReadFromJsonAsync<ApiError>();
        Assert.NotNull(inactiveSubErr);
        Assert.Equal("STUDENT_NOT_ACTIVE", inactiveSubErr.ErrorCode);
    }

    private static HttpResponseMessage JsonResponse(string json) =>
        new(HttpStatusCode.OK)
        {
            Content = new StringContent(json, Encoding.UTF8, "application/json")
        };

    private sealed class StubHttpMessageHandler(
        Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> handler) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken) =>
            handler(request, cancellationToken);
    }
}
