using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using DojoMaster.Domain.Entities;
using DojoMaster.Domain.Enums;
using DojoMaster.Infrastructure.Gateways;
using DojoMaster.Infrastructure.Persistence;
using DojoMaster.Services.Abstractions;
using DojoMaster.Services.Abstractions.Repositories;
using DojoMaster.Services.Common;
using DojoMaster.Services.DTOs;
using DojoMaster.Services.Services;
using DojoMaster.Tests.Infrastructure;
using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Xunit;

namespace DojoMaster.Tests.Notifications;

public sealed class WhatsAppBillingBotTests : IClassFixture<ApiTestFactory>
{
    private const string DevVerifyToken = "dev-whatsapp-verify-token";
    private readonly ApiTestFactory _factory;

    public WhatsAppBillingBotTests(ApiTestFactory factory)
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

    [Fact]
    public async Task ProcessDueNotifications_RoutesMinorToGuardianPhone_SkipsPaid_AndPreventsDuplicateSend()
    {
        const string slug = "dojo-whatsapp-cadence";
        var (academy, _) = await SeedAcademyWithAdminAsync(
            slug: slug,
            adminEmail: "admin@whatsappcadence.test",
            password: "AdminPassword!123");

        var fakeClient = _factory.Services.GetRequiredService<FakeWhatsAppClient>();
        fakeClient.Clear();

        var today = new DateOnly(2026, 11, 28);
        var dueIn3Days = today.AddDays(3);

        Guid minorInvoiceId;
        Guid paidInvoiceId;

        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

            db.BillingNotificationRules.Add(new BillingNotificationRule
            {
                Id = Guid.NewGuid(),
                AcademyId = academy.Id,
                TriggerType = NotificationTriggerType.BeforeDue,
                DaysOffset = -3,
                TemplateName = "cobranca_boleto_lembrete",
                IsActive = true
            });

            var guardian = new User
            {
                Id = Guid.NewGuid(),
                AcademyId = academy.Id,
                FullName = "Mariana Responsavel",
                Email = "mariana.guardian@whatsappcadence.test",
                PhoneWhatsapp = "+5521988881111",
                PasswordHash = BCrypt.Net.BCrypt.HashPassword("Guardian!123"),
                Role = UserRole.Member,
                IsActive = true
            };

            var minorStudent = new Student
            {
                Id = Guid.NewGuid(),
                AcademyId = academy.Id,
                GuardianUserId = guardian.Id,
                FullName = "Enzo Menor",
                BirthDate = new DateOnly(2015, 4, 10),
                Sex = Sex.M,
                Phone = "+5521900009999",
                Status = StudentStatus.Active,
                PlanType = PlanType.Mensal,
                PaymentMethod = PaymentMethodPreference.BoletoBolix,
                LgpdConsentAcceptedAtUtc = DateTime.UtcNow,
                LgpdConsentVersion = "v1.0",
                WaiverAcceptedAtUtc = DateTime.UtcNow
            };

            var adultStudent = new Student
            {
                Id = Guid.NewGuid(),
                AcademyId = academy.Id,
                FullName = "Roberto Adulto Pago",
                BirthDate = new DateOnly(1990, 2, 15),
                Sex = Sex.M,
                Phone = "+5521977772222",
                Status = StudentStatus.Active,
                PlanType = PlanType.Mensal,
                PaymentMethod = PaymentMethodPreference.Pix,
                LgpdConsentAcceptedAtUtc = DateTime.UtcNow,
                LgpdConsentVersion = "v1.0",
                WaiverAcceptedAtUtc = DateTime.UtcNow
            };

            var minorInvoice = new Invoice
            {
                Id = Guid.NewGuid(),
                AcademyId = academy.Id,
                StudentId = minorStudent.Id,
                ExternalChargeId = $"chg_minor_{Guid.NewGuid():N}",
                AmountCents = 19990,
                DueDate = dueIn3Days,
                Status = InvoiceStatus.Pending,
                BoletoUrl = "https://sandbox.asaas.com/b/pdf/minor-due",
                BoletoBarcode = "34191.00000 00000.000000 00000.000000 1 0000019990",
                PixCopyPaste = "000201PIXMINOR"
            };
            minorInvoiceId = minorInvoice.Id;

            var paidInvoice = new Invoice
            {
                Id = Guid.NewGuid(),
                AcademyId = academy.Id,
                StudentId = adultStudent.Id,
                ExternalChargeId = $"chg_paid_{Guid.NewGuid():N}",
                AmountCents = 25000,
                PaidAmountCents = 25000,
                DueDate = dueIn3Days,
                Status = InvoiceStatus.Paid,
                PaidAtUtc = DateTime.UtcNow
            };
            paidInvoiceId = paidInvoice.Id;

            db.Users.Add(guardian);
            db.Students.AddRange(minorStudent, adultStudent);
            db.Invoices.AddRange(minorInvoice, paidInvoice);
            await db.SaveChangesAsync();
        }

        // First run -> sends 1 message to guardian phone with minor's name, skips Paid invoice
        using (var runScope = _factory.Services.CreateScope())
        {
            var svc = runScope.ServiceProvider.GetRequiredService<IBillingNotificationService>();
            var firstCount = await svc.ProcessDueNotificationsAsync(today);
            Assert.Equal(1, firstCount);
        }

        var sentMessage = Assert.Single(fakeClient.SentMessages);
        Assert.Equal("+5521988881111", sentMessage.RecipientPhone);
        Assert.Equal("Enzo Menor", sentMessage.StudentName);
        Assert.Equal("cobranca_boleto_lembrete", sentMessage.TemplateName);
        Assert.Equal("01/12/2026", sentMessage.DueDateFormattedBr);
        Assert.Equal("https://sandbox.asaas.com/b/pdf/minor-due", sentMessage.BoletoUrl);

        // Verify DB logs
        using (var verifyScope = _factory.Services.CreateScope())
        {
            var db = verifyScope.ServiceProvider.GetRequiredService<AppDbContext>();
            var minorLogs = await db.NotificationLogs
                .IgnoreQueryFilters()
                .Where(l => l.InvoiceId == minorInvoiceId)
                .ToListAsync();
            var log = Assert.Single(minorLogs);
            Assert.Equal(NotificationTriggerType.BeforeDue, log.TriggerType);
            Assert.Equal(NotificationStatus.Sent, log.Status);
            Assert.Equal("+5521988881111", log.RecipientPhone);

            var paidLogsCount = await db.NotificationLogs
                .IgnoreQueryFilters()
                .CountAsync(l => l.InvoiceId == paidInvoiceId);
            Assert.Equal(0, paidLogsCount);
        }

        // Second run -> idempotent, returns 0 (RN-03: never duplicate same InvoiceId + TriggerType)
        using (var runScope2 = _factory.Services.CreateScope())
        {
            var svc = runScope2.ServiceProvider.GetRequiredService<IBillingNotificationService>();
            var secondCount = await svc.ProcessDueNotificationsAsync(today);
            Assert.Equal(0, secondCount);
        }

        Assert.Single(fakeClient.SentMessages);
    }

    [Fact]
    public async Task ResendWhatsApp_ForOpenInvoice_SendsManualResend_AndRejectsPaidInvoiceWith409()
    {
        const string slug = "dojo-whatsapp-resend";
        var (academy, _) = await SeedAcademyWithAdminAsync(
            slug: slug,
            adminEmail: "admin@whatsappresend.test",
            password: "AdminPassword!123");

        using var adminClient = await CreateAuthenticatedClientAsync(
            slug,
            "admin@whatsappresend.test",
            "AdminPassword!123");

        // Verify GET /api/billing/notification-rules auto-seeds defaults (D-3, D0, D+3)
        var rulesResp = await adminClient.GetAsync("/api/billing/notification-rules");
        Assert.Equal(HttpStatusCode.OK, rulesResp.StatusCode);
        var rules = await rulesResp.Content.ReadFromJsonAsync<List<BillingNotificationRuleDto>>();
        Assert.NotNull(rules);
        Assert.Equal(3, rules.Count);

        Guid openInvoiceId;
        Guid paidInvoiceId;

        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

            var student = new Student
            {
                Id = Guid.NewGuid(),
                AcademyId = academy.Id,
                FullName = "Camila Oliveira",
                BirthDate = new DateOnly(1993, 7, 22),
                Sex = Sex.F,
                Phone = "+5521966663333",
                Status = StudentStatus.Active,
                PlanType = PlanType.Mensal,
                PaymentMethod = PaymentMethodPreference.BoletoBolix,
                LgpdConsentAcceptedAtUtc = DateTime.UtcNow,
                LgpdConsentVersion = "v1.0",
                WaiverAcceptedAtUtc = DateTime.UtcNow
            };

            var openInvoice = new Invoice
            {
                Id = Guid.NewGuid(),
                AcademyId = academy.Id,
                StudentId = student.Id,
                ExternalChargeId = $"chg_open_{Guid.NewGuid():N}",
                AmountCents = 22000,
                DueDate = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(2)),
                Status = InvoiceStatus.Pending,
                BoletoUrl = "https://sandbox.asaas.com/b/pdf/open-resend",
                PixCopyPaste = "000201PIXOPENRESEND"
            };
            openInvoiceId = openInvoice.Id;

            var paidInvoice = new Invoice
            {
                Id = Guid.NewGuid(),
                AcademyId = academy.Id,
                StudentId = student.Id,
                ExternalChargeId = $"chg_paid_{Guid.NewGuid():N}",
                AmountCents = 22000,
                PaidAmountCents = 22000,
                DueDate = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(-10)),
                Status = InvoiceStatus.Paid,
                PaidAtUtc = DateTime.UtcNow.AddDays(-10)
            };
            paidInvoiceId = paidInvoice.Id;

            db.Students.Add(student);
            db.Invoices.AddRange(openInvoice, paidInvoice);
            await db.SaveChangesAsync();
        }

        // Open invoice -> 200 OK with ManualResend log
        var resendResp = await adminClient.PostAsync($"/api/invoices/{openInvoiceId}/resend-whatsapp", null);
        Assert.Equal(HttpStatusCode.OK, resendResp.StatusCode);

        var logDto = await resendResp.Content.ReadFromJsonAsync<NotificationLogDto>();
        Assert.NotNull(logDto);
        Assert.Equal(openInvoiceId, logDto.InvoiceId);
        Assert.Equal("ManualResend", logDto.TriggerType);
        Assert.Equal("Sent", logDto.Status);
        Assert.Equal("+5521966663333", logDto.RecipientPhone);
        Assert.StartsWith("wamid.fake.", logDto.ExternalMessageId);

        // Verify GET /api/billing/notifications lists it
        var listResp = await adminClient.GetAsync($"/api/billing/notifications?invoiceId={openInvoiceId}&status=Sent");
        Assert.Equal(HttpStatusCode.OK, listResp.StatusCode);
        var logs = await listResp.Content.ReadFromJsonAsync<List<NotificationLogDto>>();
        Assert.NotNull(logs);
        Assert.Single(logs);

        // Paid invoice -> 409 INVOICE_NOT_ELIGIBLE
        var paidResendResp = await adminClient.PostAsync($"/api/invoices/{paidInvoiceId}/resend-whatsapp", null);
        Assert.Equal(HttpStatusCode.Conflict, paidResendResp.StatusCode);

        var apiError = await paidResendResp.Content.ReadFromJsonAsync<ApiError>();
        Assert.NotNull(apiError);
        Assert.Equal("INVOICE_NOT_ELIGIBLE", apiError.ErrorCode);
    }

    [Fact]
    public async Task MetaWhatsAppWebhook_VerifiesChallenge_AndUpdatesDeliveryStatus()
    {
        const string slug = "dojo-whatsapp-webhook";
        var (academy, _) = await SeedAcademyWithAdminAsync(
            slug: slug,
            adminEmail: "admin@whatsappwebhook.test",
            password: "AdminPassword!123");

        using var client = _factory.CreateClient();

        // 1. Challenge verification: wrong token -> 401
        var badChallengeResp = await client.GetAsync(
            "/api/webhooks/whatsapp?hub.mode=subscribe&hub.verify_token=wrong-token&hub.challenge=123456");
        Assert.Equal(HttpStatusCode.Unauthorized, badChallengeResp.StatusCode);

        // 2. Challenge verification: valid token -> 200 OK plain text challenge
        var okChallengeResp = await client.GetAsync(
            $"/api/webhooks/whatsapp?hub.mode=subscribe&hub.verify_token={DevVerifyToken}&hub.challenge=challenge_xyz_789");
        Assert.Equal(HttpStatusCode.OK, okChallengeResp.StatusCode);
        var challengeBody = await okChallengeResp.Content.ReadAsStringAsync();
        Assert.Equal("challenge_xyz_789", challengeBody);

        // 3. Seed a Sent NotificationLog and transition Sent -> Delivered -> Read via Meta webhook
        var externalMsgId = $"wamid.meta.{Guid.NewGuid():N}";
        Guid logId;

        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

            var student = new Student
            {
                Id = Guid.NewGuid(),
                AcademyId = academy.Id,
                FullName = "Bruno Santos",
                BirthDate = new DateOnly(1992, 1, 10),
                Sex = Sex.M,
                Phone = "+5521955554444",
                Status = StudentStatus.Active,
                PlanType = PlanType.Mensal,
                PaymentMethod = PaymentMethodPreference.Pix,
                LgpdConsentAcceptedAtUtc = DateTime.UtcNow,
                LgpdConsentVersion = "v1.0",
                WaiverAcceptedAtUtc = DateTime.UtcNow
            };

            var invoice = new Invoice
            {
                Id = Guid.NewGuid(),
                AcademyId = academy.Id,
                StudentId = student.Id,
                AmountCents = 18000,
                DueDate = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(1)),
                Status = InvoiceStatus.Pending
            };

            var log = new NotificationLog
            {
                Id = Guid.NewGuid(),
                AcademyId = academy.Id,
                InvoiceId = invoice.Id,
                RecipientPhone = "+5521955554444",
                TriggerType = NotificationTriggerType.BeforeDue,
                ExternalMessageId = externalMsgId,
                Status = NotificationStatus.Sent,
                SentAtUtc = DateTime.UtcNow
            };
            logId = log.Id;

            db.Students.Add(student);
            db.Invoices.Add(invoice);
            db.NotificationLogs.Add(log);
            await db.SaveChangesAsync();
        }

        // Delivered webhook
        var deliveredPayload = new MetaWhatsAppWebhookPayload(
            Object: "whatsapp_business_account",
            Entry:
            [
                new MetaWhatsAppWebhookEntry(
                    Id: "waba_123",
                    Changes:
                    [
                        new MetaWhatsAppWebhookChange(
                            Field: "messages",
                            Value: new MetaWhatsAppWebhookValue(
                                Statuses:
                                [
                                    new MetaWhatsAppStatusUpdate(
                                        Id: externalMsgId,
                                        Status: "delivered")
                                ]))
                    ])
            ]);

        var deliveredResp = await client.PostAsJsonAsync("/api/webhooks/whatsapp", deliveredPayload);
        Assert.Equal(HttpStatusCode.OK, deliveredResp.StatusCode);

        using (var verifyScope = _factory.Services.CreateScope())
        {
            var db = verifyScope.ServiceProvider.GetRequiredService<AppDbContext>();
            var dbLog = await db.NotificationLogs.IgnoreQueryFilters().SingleAsync(l => l.Id == logId);
            Assert.Equal(NotificationStatus.Delivered, dbLog.Status);
            Assert.NotNull(dbLog.UpdatedAtUtc);
        }

        // Read webhook
        var readPayload = new MetaWhatsAppWebhookPayload(
            Object: "whatsapp_business_account",
            Entry:
            [
                new MetaWhatsAppWebhookEntry(
                    Id: "waba_123",
                    Changes:
                    [
                        new MetaWhatsAppWebhookChange(
                            Field: "messages",
                            Value: new MetaWhatsAppWebhookValue(
                                Statuses:
                                [
                                    new MetaWhatsAppStatusUpdate(
                                        Id: externalMsgId,
                                        Status: "read")
                                ]))
                    ])
            ]);

        var readResp = await client.PostAsJsonAsync("/api/webhooks/whatsapp", readPayload);
        Assert.Equal(HttpStatusCode.OK, readResp.StatusCode);

        using (var verifyScope2 = _factory.Services.CreateScope())
        {
            var db = verifyScope2.ServiceProvider.GetRequiredService<AppDbContext>();
            var dbLog = await db.NotificationLogs.IgnoreQueryFilters().SingleAsync(l => l.Id == logId);
            Assert.Equal(NotificationStatus.Read, dbLog.Status);
            Assert.NotNull(dbLog.UpdatedAtUtc);
        }
    }

    [Fact]
    public async Task MetaWhatsAppClient_SerializesTemplatePayloadAndAuthorizationHeader()
    {
        HttpRequestMessage? capturedRequest = null;
        string? capturedBody = null;

        var handler = new StubHttpMessageHandler(async (request, ct) =>
        {
            capturedRequest = request;
            capturedBody = request.Content is null
                ? null
                : await request.Content.ReadAsStringAsync(ct);

            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(
                    """{"messaging_product":"whatsapp","messages":[{"id":"wamid.HBgMNTUyMTk5OTk5MDAwMA=="}]}""",
                    Encoding.UTF8,
                    "application/json")
            };
        });

        using var httpClient = new HttpClient(handler);
        var options = Options.Create(new WhatsAppOptions
        {
            AccessToken = "EAAG_test_meta_access_token",
            PhoneNumberId = "109876543210",
            ApiVersion = "v21.0",
            WebhookVerifyToken = DevVerifyToken
        });

        var client = new MetaWhatsAppClient(httpClient, options);

        var result = await client.SendBillingTemplateAsync(new WhatsAppBillingMessage(
            RecipientPhone: "+55 (21) 99999-0000",
            TemplateName: "cobranca_boleto_lembrete",
            StudentName: "Enzo Menor",
            AmountFormattedBrl: "R$ 199,90",
            DueDateFormattedBr: "01/12/2026",
            BoletoUrl: "https://sandbox.asaas.com/b/pdf/123",
            BoletoBarcode: "34191.00000",
            PixCopyPaste: "000201PIX123"));

        Assert.True(result.Success);
        Assert.Equal("wamid.HBgMNTUyMTk5OTk5MDAwMA==", result.ExternalMessageId);
        Assert.Null(result.ErrorMessage);

        Assert.NotNull(capturedRequest);
        Assert.Equal(HttpMethod.Post, capturedRequest!.Method);
        Assert.Equal(
            "https://graph.facebook.com/v21.0/109876543210/messages",
            capturedRequest.RequestUri?.ToString());
        Assert.Equal("Bearer", capturedRequest.Headers.Authorization?.Scheme);
        Assert.Equal("EAAG_test_meta_access_token", capturedRequest.Headers.Authorization?.Parameter);

        Assert.NotNull(capturedBody);
        using var doc = JsonDocument.Parse(capturedBody!);
        var root = doc.RootElement;
        Assert.Equal("whatsapp", root.GetProperty("messaging_product").GetString());
        Assert.Equal("5521999990000", root.GetProperty("to").GetString());
        Assert.Equal("template", root.GetProperty("type").GetString());

        var template = root.GetProperty("template");
        Assert.Equal("cobranca_boleto_lembrete", template.GetProperty("name").GetString());
        Assert.Equal("pt_BR", template.GetProperty("language").GetProperty("code").GetString());

        var parameters = template.GetProperty("components")[0].GetProperty("parameters");
        var paramTexts = parameters.EnumerateArray().Select(p => p.GetProperty("text").GetString()).ToList();
        Assert.Contains("Enzo Menor", paramTexts);
        Assert.Contains("R$ 199,90", paramTexts);
        Assert.Contains("01/12/2026", paramTexts);
        Assert.Contains("https://sandbox.asaas.com/b/pdf/123", paramTexts);
        Assert.Contains("000201PIX123", paramTexts);
    }

    [Fact]
    public async Task MetaWhatsAppWebhook_ValidatesHmacSignatureWhenAppSecretConfigured_AndEnforcesMonotonicStatus()
    {
        const string appSecret = "meta-test-app-secret-2026";
        var (academy, _) = await SeedAcademyWithAdminAsync(
            slug: "dojo-whatsapp-hmac",
            adminEmail: "admin@whatsapphmac.test",
            password: "AdminPassword!123");

        var externalMsgId = $"wamid.hmac.{Guid.NewGuid():N}";
        Guid logId;

        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

            var student = new Student
            {
                Id = Guid.NewGuid(),
                AcademyId = academy.Id,
                FullName = "Aluno HMAC",
                BirthDate = new DateOnly(1994, 3, 12),
                Sex = Sex.M,
                Phone = "+5521944445555",
                Status = StudentStatus.Active,
                PlanType = PlanType.Mensal,
                PaymentMethod = PaymentMethodPreference.Pix,
                LgpdConsentAcceptedAtUtc = DateTime.UtcNow,
                LgpdConsentVersion = "v1.0",
                WaiverAcceptedAtUtc = DateTime.UtcNow
            };

            var invoice = new Invoice
            {
                Id = Guid.NewGuid(),
                AcademyId = academy.Id,
                StudentId = student.Id,
                AmountCents = 15000,
                DueDate = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(2)),
                Status = InvoiceStatus.Pending
            };

            var log = new NotificationLog
            {
                Id = Guid.NewGuid(),
                AcademyId = academy.Id,
                InvoiceId = invoice.Id,
                RecipientPhone = "+5521944445555",
                TriggerType = NotificationTriggerType.BeforeDue,
                ExternalMessageId = externalMsgId,
                Status = NotificationStatus.Read,
                SentAtUtc = DateTime.UtcNow
            };
            logId = log.Id;

            db.Students.Add(student);
            db.Invoices.Add(invoice);
            db.NotificationLogs.Add(log);
            await db.SaveChangesAsync();
        }

        using var signedFactory = _factory.WithWebHostBuilder(builder =>
            builder.UseSetting("WhatsApp:AppSecret", appSecret));
        using var client = signedFactory.CreateClient();

        var deliveredPayload = new MetaWhatsAppWebhookPayload(
            Object: "whatsapp_business_account",
            Entry:
            [
                new MetaWhatsAppWebhookEntry(
                    Id: "waba_hmac",
                    Changes:
                    [
                        new MetaWhatsAppWebhookChange(
                            Field: "messages",
                            Value: new MetaWhatsAppWebhookValue(
                                Statuses:
                                [
                                    new MetaWhatsAppStatusUpdate(
                                        Id: externalMsgId,
                                        Status: "delivered")
                                ]))
                    ])
            ]);

        var rawJson = JsonSerializer.Serialize(deliveredPayload);
        var rawBytes = Encoding.UTF8.GetBytes(rawJson);

        // 1. Missing signature -> 401 INVALID_WEBHOOK_SIGNATURE
        var missingResp = await client.PostAsync(
            "/api/webhooks/whatsapp",
            new StringContent(rawJson, Encoding.UTF8, "application/json"));
        Assert.Equal(HttpStatusCode.Unauthorized, missingResp.StatusCode);
        var missingErr = await missingResp.Content.ReadFromJsonAsync<ApiError>();
        Assert.NotNull(missingErr);
        Assert.Equal("INVALID_WEBHOOK_SIGNATURE", missingErr.ErrorCode);

        // 2. Invalid signature -> 401 INVALID_WEBHOOK_SIGNATURE
        using var invalidReq = new HttpRequestMessage(HttpMethod.Post, "/api/webhooks/whatsapp")
        {
            Content = new StringContent(rawJson, Encoding.UTF8, "application/json")
        };
        invalidReq.Headers.Add("X-Hub-Signature-256", "sha256=deadbeef");
        var invalidResp = await client.SendAsync(invalidReq);
        Assert.Equal(HttpStatusCode.Unauthorized, invalidResp.StatusCode);
        var invalidErr = await invalidResp.Content.ReadFromJsonAsync<ApiError>();
        Assert.NotNull(invalidErr);
        Assert.Equal("INVALID_WEBHOOK_SIGNATURE", invalidErr.ErrorCode);

        // 3. Valid HMAC-SHA256 signature -> 200 OK, and Read does NOT regress to Delivered
        var validSig = "sha256=" + Convert.ToHexStringLower(
            HMACSHA256.HashData(Encoding.UTF8.GetBytes(appSecret), rawBytes));
        using var validReq = new HttpRequestMessage(HttpMethod.Post, "/api/webhooks/whatsapp")
        {
            Content = new ByteArrayContent(rawBytes)
        };
        validReq.Content.Headers.ContentType = new MediaTypeHeaderValue("application/json");
        validReq.Headers.Add("X-Hub-Signature-256", validSig);

        var validResp = await client.SendAsync(validReq);
        Assert.Equal(HttpStatusCode.OK, validResp.StatusCode);

        using var verifyScope = _factory.Services.CreateScope();
        var verifyDb = verifyScope.ServiceProvider.GetRequiredService<AppDbContext>();
        var dbLog = await verifyDb.NotificationLogs.IgnoreQueryFilters().SingleAsync(l => l.Id == logId);
        Assert.Equal(NotificationStatus.Read, dbLog.Status);
    }

    [Fact]
    public async Task ProcessDueNotifications_IsolatesPerInvoiceFault_AndContinuesToRemainingInvoices()
    {
        var (academy, _) = await SeedAcademyWithAdminAsync(
            slug: "dojo-whatsapp-fault-isolation",
            adminEmail: "admin@whatsappfault.test",
            password: "AdminPassword!123");

        var today = new DateOnly(2027, 2, 15);
        var targetDueDate = today.AddDays(3);

        Guid invoice1Id;
        Guid invoice2Id;

        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

            db.BillingNotificationRules.Add(new BillingNotificationRule
            {
                Id = Guid.NewGuid(),
                AcademyId = academy.Id,
                TriggerType = NotificationTriggerType.BeforeDue,
                DaysOffset = -3,
                TemplateName = "cobranca_boleto_lembrete",
                IsActive = true
            });

            var student1 = new Student
            {
                Id = Guid.NewGuid(),
                AcademyId = academy.Id,
                FullName = "Aluno Falha Um",
                BirthDate = new DateOnly(1990, 1, 1),
                Sex = Sex.M,
                Phone = "+5521911110001",
                Status = StudentStatus.Active,
                PlanType = PlanType.Mensal,
                PaymentMethod = PaymentMethodPreference.Pix,
                LgpdConsentAcceptedAtUtc = DateTime.UtcNow,
                LgpdConsentVersion = "v1.0",
                WaiverAcceptedAtUtc = DateTime.UtcNow
            };

            var student2 = new Student
            {
                Id = Guid.NewGuid(),
                AcademyId = academy.Id,
                FullName = "Aluno Sucesso Dois",
                BirthDate = new DateOnly(1991, 2, 2),
                Sex = Sex.F,
                Phone = "+5521922220002",
                Status = StudentStatus.Active,
                PlanType = PlanType.Mensal,
                PaymentMethod = PaymentMethodPreference.Pix,
                LgpdConsentAcceptedAtUtc = DateTime.UtcNow,
                LgpdConsentVersion = "v1.0",
                WaiverAcceptedAtUtc = DateTime.UtcNow
            };

            var invoice1 = new Invoice
            {
                Id = Guid.NewGuid(),
                AcademyId = academy.Id,
                StudentId = student1.Id,
                AmountCents = 20000,
                DueDate = targetDueDate,
                Status = InvoiceStatus.Pending
            };
            invoice1Id = invoice1.Id;

            var invoice2 = new Invoice
            {
                Id = Guid.NewGuid(),
                AcademyId = academy.Id,
                StudentId = student2.Id,
                AmountCents = 20000,
                DueDate = targetDueDate,
                Status = InvoiceStatus.Pending
            };
            invoice2Id = invoice2.Id;

            db.Students.AddRange(student1, student2);
            db.Invoices.AddRange(invoice1, invoice2);
            await db.SaveChangesAsync();
        }

        var throwingClient = new FailFirstWhatsAppClient();

        using (var scope = _factory.Services.CreateScope())
        {
            var sp = scope.ServiceProvider;
            var svc = new BillingNotificationService(
                sp.GetRequiredService<INotificationRuleRepository>(),
                sp.GetRequiredService<INotificationLogRepository>(),
                sp.GetRequiredService<IInvoiceRepository>(),
                throwingClient,
                sp.GetRequiredService<ITenantContext>(),
                sp.GetRequiredService<IUnitOfWork>());

            var sentCount = await svc.ProcessDueNotificationsAsync(today);
            Assert.Equal(1, sentCount);
        }

        Assert.Equal(2, throwingClient.AttemptCount);

        using var verifyScope = _factory.Services.CreateScope();
        var verifyDb = verifyScope.ServiceProvider.GetRequiredService<AppDbContext>();
        var logs = await verifyDb.NotificationLogs
            .IgnoreQueryFilters()
            .Where(l => l.InvoiceId == invoice1Id || l.InvoiceId == invoice2Id)
            .ToListAsync();

        Assert.Equal(2, logs.Count);
        Assert.Single(logs, l => l.Status == NotificationStatus.Failed && l.ErrorMessage!.Contains("Simulated Meta timeout"));
        Assert.Single(logs, l => l.Status == NotificationStatus.Sent);
    }

    private sealed class FailFirstWhatsAppClient : IWhatsAppClient
    {
        public int AttemptCount { get; private set; }

        public Task<WhatsAppSendResult> SendBillingTemplateAsync(
            WhatsAppBillingMessage message,
            CancellationToken ct = default)
        {
            AttemptCount++;
            if (AttemptCount == 1)
            {
                throw new HttpRequestException("Simulated Meta timeout");
            }

            return Task.FromResult(new WhatsAppSendResult(
                Success: true,
                ExternalMessageId: $"wamid.ok.{Guid.NewGuid():N}",
                ErrorMessage: null));
        }
    }

    private sealed class StubHttpMessageHandler(
        Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> handler) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken) =>
            handler(request, cancellationToken);
    }
}
