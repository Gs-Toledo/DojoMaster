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

namespace DojoMaster.Tests.Dashboards;

public sealed class AdminDashboardTests : IClassFixture<ApiTestFactory>
{
    private readonly ApiTestFactory _factory;

    public AdminDashboardTests(ApiTestFactory factory)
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

    private static Student BuildStudent(
        Guid academyId,
        string fullName,
        StudentStatus status = StudentStatus.Active,
        MedicalCertificateStatus certStatus = MedicalCertificateStatus.NotRequired) =>
        new()
        {
            Id = Guid.NewGuid(),
            AcademyId = academyId,
            FullName = fullName,
            BirthDate = new DateOnly(1995, 5, 10),
            Sex = Sex.M,
            Email = $"{Guid.NewGuid():N}@student.test",
            Phone = "+5521999990000",
            Status = status,
            MedicalCertificateStatus = certStatus,
            PlanType = PlanType.Mensal,
            PaymentMethod = PaymentMethodPreference.Pix,
            LgpdConsentAcceptedAtUtc = DateTime.UtcNow,
            LgpdConsentVersion = "v1.0",
            WaiverAcceptedAtUtc = DateTime.UtcNow
        };

    [Fact]
    public async Task GetFinancialDashboard_AggregatesExpectedVsReceived_OverdueTotals_AndExcludesCanceledAndWaived()
    {
        const string slug = "dojo-dash-financial";
        var (academy, _) = await SeedAcademyWithAdminAsync(
            slug: slug,
            adminEmail: "admin@dashfin.test",
            password: "AdminPassword!123");

        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var targetYear = today.Year;
        var targetMonth = today.Month;
        var monthStart = new DateOnly(targetYear, targetMonth, 1);

        // Ensure upcoming pending invoice falls both in target month (or near today) and within [today, today+7].
        // To keep target month aggregation deterministic even near month boundaries, pick a due date in target month
        // for month-scoped invoices, and seed an upcoming pending invoice at today.AddDays(3) (which may or may not
        // be in targetMonth if today is near month end — handle both cleanly!).
        var upcomingDueDate = today.AddDays(3);
        var upcomingIsInTargetMonth = upcomingDueDate.Year == targetYear && upcomingDueDate.Month == targetMonth;

        Guid paidInvoiceId;
        Guid upcomingPendingInvoiceId;
        Guid overdueCurrentMonthId;
        Guid overduePreviousMonthId;

        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

            var studentA = BuildStudent(academy.Id, "Ana Pagante");
            var studentB = BuildStudent(academy.Id, "Bruno Atrasado");
            var studentC = BuildStudent(academy.Id, "Carla Pendente");
            var studentD = BuildStudent(academy.Id, "Diego Cancelado");

            db.Students.AddRange(studentA, studentB, studentC, studentD);

            // 1. Paid in target month with fine in PaidAmountCents (Amount: 20000, PaidAmount: 20500)
            var paidInvoice = new Invoice
            {
                Id = Guid.NewGuid(),
                AcademyId = academy.Id,
                StudentId = studentA.Id,
                AmountCents = 20000,
                PaidAmountCents = 20500,
                DueDate = monthStart.AddDays(4),
                Status = InvoiceStatus.Paid,
                PaidAtUtc = DateTime.UtcNow.AddDays(-1)
            };
            paidInvoiceId = paidInvoice.Id;

            // 2. Pending upcoming in 3 days (Amount: 18000)
            var upcomingPendingInvoice = new Invoice
            {
                Id = Guid.NewGuid(),
                AcademyId = academy.Id,
                StudentId = studentC.Id,
                AmountCents = 18000,
                DueDate = upcomingDueDate,
                Status = InvoiceStatus.Pending
            };
            upcomingPendingInvoiceId = upcomingPendingInvoice.Id;

            // 3. Pending far in the future (15 days out) — should NOT appear in UpcomingDueInvoices
            var farPendingDueDate = today.AddDays(15);
            var farPendingIsInTargetMonth = farPendingDueDate.Year == targetYear && farPendingDueDate.Month == targetMonth;
            var farPendingInvoice = new Invoice
            {
                Id = Guid.NewGuid(),
                AcademyId = academy.Id,
                StudentId = studentC.Id,
                AmountCents = 12000,
                DueDate = farPendingDueDate,
                Status = InvoiceStatus.Pending
            };

            // 4. Overdue in target month (Student B, Amount: 15000)
            var overdueCurrentMonth = new Invoice
            {
                Id = Guid.NewGuid(),
                AcademyId = academy.Id,
                StudentId = studentB.Id,
                AmountCents = 15000,
                DueDate = monthStart.AddDays(1),
                Status = InvoiceStatus.Overdue
            };
            overdueCurrentMonthId = overdueCurrentMonth.Id;

            // 5. Overdue in previous month (same Student B -> OverdueStudentsCount stays 1, Amount: 14000)
            var overduePreviousMonth = new Invoice
            {
                Id = Guid.NewGuid(),
                AcademyId = academy.Id,
                StudentId = studentB.Id,
                AmountCents = 14000,
                DueDate = monthStart.AddMonths(-1).AddDays(5),
                Status = InvoiceStatus.Overdue
            };
            overduePreviousMonthId = overduePreviousMonth.Id;

            // 6. Canceled in target month (Amount: 50000) -> MUST be excluded from ExpectedRevenueCents
            var canceledInvoice = new Invoice
            {
                Id = Guid.NewGuid(),
                AcademyId = academy.Id,
                StudentId = studentD.Id,
                AmountCents = 50000,
                DueDate = monthStart.AddDays(2),
                Status = InvoiceStatus.Canceled,
                CanceledReason = "Cancelada"
            };

            // 7. Waived in target month (Amount: 30000) -> MUST be excluded from ExpectedRevenueCents
            var waivedInvoice = new Invoice
            {
                Id = Guid.NewGuid(),
                AcademyId = academy.Id,
                StudentId = studentD.Id,
                AmountCents = 30000,
                DueDate = monthStart.AddDays(3),
                Status = InvoiceStatus.Waived,
                CanceledReason = "Isenção"
            };

            db.Invoices.AddRange(
                paidInvoice,
                upcomingPendingInvoice,
                farPendingInvoice,
                overdueCurrentMonth,
                overduePreviousMonth,
                canceledInvoice,
                waivedInvoice);

            await db.SaveChangesAsync();

            var expectedRevenue = 20000L + 15000L
                + (upcomingIsInTargetMonth ? 18000L : 0L)
                + (farPendingIsInTargetMonth ? 12000L : 0L);

            using var adminClient = await CreateAuthenticatedClientAsync(
                slug,
                "admin@dashfin.test",
                "AdminPassword!123");

            var response = await adminClient.GetAsync($"/api/dashboard/financial?year={targetYear}&month={targetMonth}");
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);

            var dto = await response.Content.ReadFromJsonAsync<FinancialDashboardDto>();
            Assert.NotNull(dto);
            Assert.Equal(targetYear, dto.Year);
            Assert.Equal(targetMonth, dto.Month);
            Assert.Equal(expectedRevenue, dto.ExpectedRevenueCents);
            Assert.Equal(20500L, dto.ReceivedRevenueCents);
            Assert.Equal(29000L, dto.OverdueAmountCents);
            Assert.Equal(1, dto.OverdueStudentsCount);

            var upcoming = Assert.Single(dto.UpcomingDueInvoices);
            Assert.Equal(upcomingPendingInvoiceId, upcoming.InvoiceId);
            Assert.Equal("Carla Pendente", upcoming.StudentName);
            Assert.Equal(18000, upcoming.AmountCents);
            Assert.Equal(upcomingDueDate, upcoming.DueDate);
            Assert.Equal("Pending", upcoming.Status);

            Assert.Equal(2, dto.OverdueInvoices.Count);
            Assert.Equal(overduePreviousMonthId, dto.OverdueInvoices[0].InvoiceId);
            Assert.Equal(overdueCurrentMonthId, dto.OverdueInvoices[1].InvoiceId);
            Assert.All(dto.OverdueInvoices, i =>
            {
                Assert.Equal("Bruno Atrasado", i.StudentName);
                Assert.Equal("Overdue", i.Status);
            });

            // Also verify invalid month returns 400 INVALID_REQUEST
            var invalidResp = await adminClient.GetAsync("/api/dashboard/financial?year=2026&month=13");
            Assert.Equal(HttpStatusCode.BadRequest, invalidResp.StatusCode);
            var invalidError = await invalidResp.Content.ReadFromJsonAsync<ApiError>();
            Assert.NotNull(invalidError);
            Assert.Equal("INVALID_REQUEST", invalidError.ErrorCode);
        }

        Assert.NotEqual(Guid.Empty, paidInvoiceId);
    }

    [Fact]
    public async Task GetStudentsDashboard_AggregatesStatusCounts_Modalities_PendingCerts_AndComorbidities()
    {
        const string slug = "dojo-dash-students";
        var (academy, admin) = await SeedAcademyWithAdminAsync(
            slug: slug,
            adminEmail: "admin@dashstudents.test",
            password: "AdminPassword!123");

        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

            var bjj = new Modality { Id = Guid.NewGuid(), AcademyId = academy.Id, Name = "Jiu-Jitsu", IsActive = true };
            var muay = new Modality { Id = Guid.NewGuid(), AcademyId = academy.Id, Name = "Muay Thai", IsActive = true };
            var judo = new Modality { Id = Guid.NewGuid(), AcademyId = academy.Id, Name = "Judô", IsActive = true };
            db.Modalities.AddRange(bjj, muay, judo);

            // Active 1: BJJ + Muay Thai, PendingUpload cert, 2 active comorbidities (counts as 1 distinct student)
            var active1 = BuildStudent(academy.Id, "Ativo Um", StudentStatus.Active, MedicalCertificateStatus.PendingUpload);
            // Active 2: BJJ, Approved cert, 1 inactive comorbidity (does NOT count as active comorbidity)
            var active2 = BuildStudent(academy.Id, "Ativo Dois", StudentStatus.Active, MedicalCertificateStatus.Approved);
            // Active 3: Judô, Rejected cert, no comorbidities
            var active3 = BuildStudent(academy.Id, "Ativo Tres", StudentStatus.Active, MedicalCertificateStatus.Rejected);
            // Paused 1: BJJ (paused -> excluded from ByModality), PendingReview cert, 1 active comorbidity
            var paused1 = BuildStudent(academy.Id, "Pausado Um", StudentStatus.Paused, MedicalCertificateStatus.PendingReview);
            // Inactive 1: NotRequired cert
            var inactive1 = BuildStudent(academy.Id, "Inativo Um", StudentStatus.Inactive, MedicalCertificateStatus.NotRequired);
            // Anonymized 1: BJJ, PendingUpload cert, active comorbidity -> MUST be excluded from ALL counts
            var anonymized1 = BuildStudent(academy.Id, "Anonimo Um", StudentStatus.Anonymized, MedicalCertificateStatus.PendingUpload);

            db.Students.AddRange(active1, active2, active3, paused1, inactive1, anonymized1);

            db.StudentModalities.AddRange(
                new StudentModality { StudentId = active1.Id, ModalityId = bjj.Id },
                new StudentModality { StudentId = active1.Id, ModalityId = muay.Id },
                new StudentModality { StudentId = active2.Id, ModalityId = bjj.Id },
                new StudentModality { StudentId = active3.Id, ModalityId = judo.Id },
                new StudentModality { StudentId = paused1.Id, ModalityId = bjj.Id },
                new StudentModality { StudentId = anonymized1.Id, ModalityId = bjj.Id });

            db.ComorbidityFlags.AddRange(
                new ComorbidityFlag
                {
                    AcademyId = academy.Id,
                    StudentId = active1.Id,
                    CreatedByUserId = admin.Id,
                    Title = "Asma",
                    Severity = ComorbiditySeverity.Attention,
                    IsActive = true
                },
                new ComorbidityFlag
                {
                    AcademyId = academy.Id,
                    StudentId = active1.Id,
                    CreatedByUserId = admin.Id,
                    Title = "Hipertensão",
                    Severity = ComorbiditySeverity.Critical,
                    IsActive = true
                },
                new ComorbidityFlag
                {
                    AcademyId = academy.Id,
                    StudentId = active2.Id,
                    CreatedByUserId = admin.Id,
                    Title = "Lesão antiga",
                    Severity = ComorbiditySeverity.Info,
                    IsActive = false
                },
                new ComorbidityFlag
                {
                    AcademyId = academy.Id,
                    StudentId = paused1.Id,
                    CreatedByUserId = admin.Id,
                    Title = "Diabetes",
                    Severity = ComorbiditySeverity.Attention,
                    IsActive = true
                },
                new ComorbidityFlag
                {
                    AcademyId = academy.Id,
                    StudentId = anonymized1.Id,
                    CreatedByUserId = admin.Id,
                    Title = "Anon flag",
                    Severity = ComorbiditySeverity.Attention,
                    IsActive = true
                });

            await db.SaveChangesAsync();
        }

        using var adminClient = await CreateAuthenticatedClientAsync(
            slug,
            "admin@dashstudents.test",
            "AdminPassword!123");

        var response = await adminClient.GetAsync("/api/dashboard/students");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var dto = await response.Content.ReadFromJsonAsync<StudentsDashboardDto>();
        Assert.NotNull(dto);
        Assert.Equal(3, dto.ActiveStudentsCount);
        Assert.Equal(1, dto.PausedStudentsCount);
        Assert.Equal(1, dto.InactiveStudentsCount);
        Assert.Equal(3, dto.PendingMedicalCertificateCount); // active1 (PendingUpload), active3 (Rejected), paused1 (PendingReview); anonymized1 excluded
        Assert.Equal(2, dto.StudentsWithComorbiditiesCount); // active1 + paused1; active2 inactive flag & anonymized1 excluded

        Assert.Equal(3, dto.ByModality.Count);
        // Ordered by StudentCount desc, then ModalityName asc
        Assert.Equal(new ModalityCountDto("Jiu-Jitsu", 2), dto.ByModality[0]);
        Assert.Equal(new ModalityCountDto("Judô", 1), dto.ByModality[1]);
        Assert.Equal(new ModalityCountDto("Muay Thai", 1), dto.ByModality[2]);
    }

    [Fact]
    public async Task DashboardEndpoints_AsMemberOrTeacher_Return403Forbidden_AndEnforceTenantIsolation()
    {
        const string slugA = "dojo-dash-iso-a";
        const string slugB = "dojo-dash-iso-b";

        var (academyA, _) = await SeedAcademyWithAdminAsync(
            slug: slugA,
            adminEmail: "admin@dashisoa.test",
            password: "AdminPassword!123");

        await SeedAcademyWithAdminAsync(
            slug: slugB,
            adminEmail: "admin@dashisob.test",
            password: "AdminPassword!123");

        // Seed Teacher & Member users + Student & Overdue Invoice in Academy A
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

            var teacherUser = new User
            {
                Id = Guid.NewGuid(),
                AcademyId = academyA.Id,
                Email = "teacher@dashisoa.test",
                PasswordHash = BCrypt.Net.BCrypt.HashPassword("Teacher!123"),
                Role = UserRole.Teacher,
                IsActive = true
            };

            var memberUser = new User
            {
                Id = Guid.NewGuid(),
                AcademyId = academyA.Id,
                Email = "member@dashisoa.test",
                PasswordHash = BCrypt.Net.BCrypt.HashPassword("Member!123"),
                Role = UserRole.Member,
                IsActive = true
            };

            var studentA = BuildStudent(academyA.Id, "Aluno Academia A", StudentStatus.Active, MedicalCertificateStatus.PendingUpload);
            var today = DateOnly.FromDateTime(DateTime.UtcNow);
            var overdueInvoiceA = new Invoice
            {
                Id = Guid.NewGuid(),
                AcademyId = academyA.Id,
                StudentId = studentA.Id,
                AmountCents = 25000,
                DueDate = today.AddDays(-2),
                Status = InvoiceStatus.Overdue
            };

            db.Users.AddRange(teacherUser, memberUser);
            db.Students.Add(studentA);
            db.Invoices.Add(overdueInvoiceA);
            await db.SaveChangesAsync();
        }

        // 1. Teacher receives 403 on both dashboard endpoints
        using var teacherClient = await CreateAuthenticatedClientAsync(slugA, "teacher@dashisoa.test", "Teacher!123");
        Assert.Equal(HttpStatusCode.Forbidden, (await teacherClient.GetAsync("/api/dashboard/financial")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await teacherClient.GetAsync("/api/dashboard/students")).StatusCode);

        // 2. Member receives 403 on both dashboard endpoints
        using var memberClient = await CreateAuthenticatedClientAsync(slugA, "member@dashisoa.test", "Member!123");
        Assert.Equal(HttpStatusCode.Forbidden, (await memberClient.GetAsync("/api/dashboard/financial")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await memberClient.GetAsync("/api/dashboard/students")).StatusCode);

        // 3. Academy B Admin sees zero of Academy A's metrics
        using var adminBClient = await CreateAuthenticatedClientAsync(slugB, "admin@dashisob.test", "AdminPassword!123");

        var finRespB = await adminBClient.GetAsync("/api/dashboard/financial");
        Assert.Equal(HttpStatusCode.OK, finRespB.StatusCode);
        var finB = await finRespB.Content.ReadFromJsonAsync<FinancialDashboardDto>();
        Assert.NotNull(finB);
        Assert.Equal(0L, finB.ExpectedRevenueCents);
        Assert.Equal(0L, finB.ReceivedRevenueCents);
        Assert.Equal(0L, finB.OverdueAmountCents);
        Assert.Equal(0, finB.OverdueStudentsCount);
        Assert.Empty(finB.UpcomingDueInvoices);
        Assert.Empty(finB.OverdueInvoices);

        var stuRespB = await adminBClient.GetAsync("/api/dashboard/students");
        Assert.Equal(HttpStatusCode.OK, stuRespB.StatusCode);
        var stuB = await stuRespB.Content.ReadFromJsonAsync<StudentsDashboardDto>();
        Assert.NotNull(stuB);
        Assert.Equal(0, stuB.ActiveStudentsCount);
        Assert.Equal(0, stuB.PausedStudentsCount);
        Assert.Equal(0, stuB.InactiveStudentsCount);
        Assert.Equal(0, stuB.PendingMedicalCertificateCount);
        Assert.Equal(0, stuB.StudentsWithComorbiditiesCount);
        Assert.Empty(stuB.ByModality);
    }
}
