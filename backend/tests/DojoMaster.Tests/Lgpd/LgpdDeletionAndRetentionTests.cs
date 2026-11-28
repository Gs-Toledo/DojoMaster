using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using DojoMaster.Domain.Entities;
using DojoMaster.Domain.Enums;
using DojoMaster.Infrastructure.Persistence;
using DojoMaster.Services.Abstractions;
using DojoMaster.Services.Common;
using DojoMaster.Services.DTOs;
using DojoMaster.Services.Services;
using DojoMaster.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace DojoMaster.Tests.Lgpd;

public sealed class LgpdDeletionAndRetentionTests : IClassFixture<ApiTestFactory>
{
    private readonly ApiTestFactory _factory;

    // 1x1 transparent PNG
    private const string SamplePngBase64 =
        "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mNkYAAAAAYAAjCB0C8AAAAASUVORK5CYII=";

    public LgpdDeletionAndRetentionTests(ApiTestFactory factory)
    {
        _factory = factory;
    }

    private async Task<(Academy Academy, User Admin, Modality Modality)> SeedAcademyAsync(
        string slug,
        string name,
        string adminEmail,
        string password,
        int defaultRetentionDays = 1825)
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        var academy = new Academy
        {
            Id = Guid.NewGuid(),
            Name = name,
            Slug = slug,
            DefaultRetentionDays = defaultRetentionDays,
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

        var modality = new Modality
        {
            Id = Guid.NewGuid(),
            AcademyId = academy.Id,
            Name = "Jiu-Jitsu"
        };

        db.Academies.Add(academy);
        db.Users.Add(admin);
        db.Modalities.Add(modality);
        await db.SaveChangesAsync();

        return (academy, admin, modality);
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
    public async Task DeleteStudentData_WhenStatusIsActive_Returns409_ActiveEnrollmentDeleteBlocked()
    {
        var (_, _, modality) = await SeedAcademyAsync(
            slug: "dojo-lgpd-active",
            name: "CT LGPD Active",
            adminEmail: "admin@lgpdactive.test",
            password: "AdminPassword!123");

        using var publicClient = _factory.CreateClient();
        var enrollResp = await publicClient.PostAsJsonAsync(
            "/api/public/academies/dojo-lgpd-active/enroll",
            new EnrollStudentRequest(
                FullName: "Aluno Ativo LGPD",
                Cpf: "111.222.333-44",
                BirthDate: new DateOnly(1995, 5, 10),
                Sex: Sex.M,
                AvatarUrl: null,
                AddressJson: "{\"city\":\"Niterói\"}",
                Email: "ativo@lgpdactive.test",
                Phone: "(21) 99999-1111",
                Password: "StudentPassword!123",
                EnrollmentDate: new DateOnly(2026, 11, 27),
                PlanType: PlanType.Mensal,
                PaymentMethod: PaymentMethodPreference.Pix,
                ModalityIds: [modality.Id],
                OtherModalityName: null,
                TeacherIds: null,
                Guardian: null,
                Parq: new ParqInput(false, false, false, false, false, false, false, false, "Niterói/RJ"),
                LegacyPaperSigned: false,
                WaiverAccepted: true,
                WaiverStudentSignatureBase64: $"data:image/png;base64,{SamplePngBase64}",
                WaiverGuardianSignatureBase64: null,
                LgpdConsentAccepted: true,
                LgpdConsentVersion: "v1.0"));
        Assert.Equal(HttpStatusCode.Created, enrollResp.StatusCode);
        var student = await enrollResp.Content.ReadFromJsonAsync<StudentDetailDto>();
        Assert.NotNull(student);

        using var studentClient = await CreateAuthenticatedClientAsync(
            "dojo-lgpd-active",
            "ativo@lgpdactive.test",
            "StudentPassword!123");

        var deleteResp = await studentClient.PostAsync($"/api/lgpd/students/{student.Id}/delete", null);
        Assert.Equal(HttpStatusCode.Conflict, deleteResp.StatusCode);

        var err = await deleteResp.Content.ReadFromJsonAsync<ApiError>();
        Assert.NotNull(err);
        Assert.Equal("ACTIVE_ENROLLMENT_DELETE_BLOCKED", err.ErrorCode);
    }

    [Fact]
    public async Task DeleteStudentData_WhenStatusIsInactive_PurgesStorageFilesDeletesHealthDataAnonymizesPiiAndWritesPiiFreeAuditLog()
    {
        var (academy, _, modality) = await SeedAcademyAsync(
            slug: "dojo-lgpd-delete",
            name: "CT LGPD Delete",
            adminEmail: "admin@lgpddelete.test",
            password: "AdminPassword!123",
            defaultRetentionDays: 365);

        var fileStorage = _factory.Services.GetRequiredService<IFileStorage>();
        var avatarKey = await fileStorage.SaveBase64Async($"avatars/{academy.Id:N}", "student-avatar", SamplePngBase64, "image/png");

        using var publicClient = _factory.CreateClient();
        var enrollResp = await publicClient.PostAsJsonAsync(
            "/api/public/academies/dojo-lgpd-delete/enroll",
            new EnrollStudentRequest(
                FullName: "João Carlos da Silva",
                Cpf: "222.333.444-55",
                BirthDate: new DateOnly(1992, 8, 15),
                Sex: Sex.M,
                AvatarUrl: avatarKey,
                AddressJson: "{\"street\":\"Rua Secreta, 99\",\"city\":\"Niterói\"}",
                Email: "joao.silva@lgpddelete.test",
                Phone: "(21) 98888-7777",
                Password: "StudentPassword!123",
                EnrollmentDate: new DateOnly(2026, 11, 27),
                PlanType: PlanType.Anual,
                PaymentMethod: PaymentMethodPreference.Pix,
                ModalityIds: [modality.Id],
                OtherModalityName: "Luta Livre",
                TeacherIds: null,
                Guardian: null,
                Parq: new ParqInput(true, false, false, false, false, false, false, false, "Niterói/RJ"),
                LegacyPaperSigned: false,
                WaiverAccepted: true,
                WaiverStudentSignatureBase64: $"data:image/png;base64,{SamplePngBase64}",
                WaiverGuardianSignatureBase64: $"data:image/png;base64,{SamplePngBase64}",
                LgpdConsentAccepted: true,
                LgpdConsentVersion: "v1.0"));
        Assert.Equal(HttpStatusCode.Created, enrollResp.StatusCode);
        var enrolled = await enrollResp.Content.ReadFromJsonAsync<StudentDetailDto>();
        Assert.NotNull(enrolled);

        // Login as student (also creates a RefreshToken that must be revoked upon anonymization)
        using var studentClient = await CreateAuthenticatedClientAsync(
            "dojo-lgpd-delete",
            "joao.silva@lgpddelete.test",
            "StudentPassword!123");

        // Upload medical certificate
        var certUploadResp = await studentClient.PostAsJsonAsync(
            $"/api/students/{enrolled.Id}/medical-certificate",
            new UploadMedicalCertificateRequest(SamplePngBase64, "image/png"));
        Assert.Equal(HttpStatusCode.OK, certUploadResp.StatusCode);

        // Add comorbidity as Admin
        using var adminClient = await CreateAuthenticatedClientAsync(
            "dojo-lgpd-delete",
            "admin@lgpddelete.test",
            "AdminPassword!123");

        var comorbResp = await adminClient.PostAsJsonAsync(
            $"/api/students/{enrolled.Id}/comorbidities",
            new CreateComorbidityRequest("Asma", "Uso de bombinha", "Attention"));
        Assert.Equal(HttpStatusCode.Created, comorbResp.StatusCode);

        // Capture storage keys before deletion
        string? storedAvatarKey;
        string? storedCertKey;
        string? storedStudentSigKey;
        string? storedGuardianSigKey;
        Guid? studentUserId;
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var before = await db.Students.IgnoreQueryFilters().FirstAsync(s => s.Id == enrolled.Id);
            storedAvatarKey = before.AvatarUrl;
            storedCertKey = before.MedicalCertificateUrl;
            storedStudentSigKey = before.WaiverStudentSignatureUrl;
            storedGuardianSigKey = before.WaiverGuardianSignatureUrl;
            studentUserId = before.UserId;
        }

        Assert.NotNull(storedAvatarKey);
        Assert.NotNull(storedCertKey);
        Assert.NotNull(storedStudentSigKey);
        Assert.NotNull(storedGuardianSigKey);
        Assert.NotNull(await fileStorage.ReadBytesAsync(storedAvatarKey!));
        Assert.NotNull(await fileStorage.ReadBytesAsync(storedCertKey!));
        Assert.NotNull(await fileStorage.ReadBytesAsync(storedStudentSigKey!));
        Assert.NotNull(await fileStorage.ReadBytesAsync(storedGuardianSigKey!));

        // Transition student to Inactive via PATCH /api/students/{id}/status
        var statusResp = await adminClient.PatchAsJsonAsync(
            $"/api/students/{enrolled.Id}/status",
            new UpdateStudentStatusRequest("Inactive"));
        Assert.Equal(HttpStatusCode.OK, statusResp.StatusCode);

        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var inactivated = await db.Students.IgnoreQueryFilters().FirstAsync(s => s.Id == enrolled.Id);
            Assert.Equal(StudentStatus.Inactive, inactivated.Status);
            Assert.NotNull(inactivated.InactivatedAtUtc);
            Assert.NotNull(inactivated.DataRetentionUntilUtc);
            var retentionSpan = inactivated.DataRetentionUntilUtc!.Value - inactivated.InactivatedAtUtc!.Value;
            Assert.InRange(retentionSpan.TotalDays, 364.9, 365.1);
        }

        // Request LGPD deletion as the owning student
        var deleteResp = await studentClient.PostAsync($"/api/lgpd/students/{enrolled.Id}/delete", null);
        Assert.Equal(HttpStatusCode.NoContent, deleteResp.StatusCode);

        // Verify storage files are physically deleted
        Assert.Null(await fileStorage.ReadBytesAsync(storedAvatarKey!));
        Assert.Null(await fileStorage.ReadBytesAsync(storedCertKey!));
        Assert.Null(await fileStorage.ReadBytesAsync(storedStudentSigKey!));
        Assert.Null(await fileStorage.ReadBytesAsync(storedGuardianSigKey!));

        // Verify DB state: anonymized PII, purged health data, deactivated user & revoked refresh tokens, PII-free audit logs
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var after = await db.Students.IgnoreQueryFilters().FirstAsync(s => s.Id == enrolled.Id);

            Assert.Equal(StudentStatus.Anonymized, after.Status);
            Assert.Null(after.UserId);
            Assert.Null(after.GuardianUserId);
            Assert.Equal("Titular Anonimizado", after.FullName);
            Assert.Null(after.Cpf);
            Assert.Null(after.Email);
            Assert.Null(after.Phone);
            Assert.Null(after.AddressJson);
            Assert.Null(after.AvatarUrl);
            Assert.Null(after.MedicalCertificateUrl);
            Assert.Null(after.WaiverStudentSignatureUrl);
            Assert.Null(after.WaiverGuardianSignatureUrl);
            Assert.Null(after.OtherModalityName);
            Assert.NotNull(after.AnonymizedAtUtc);

            var parqCount = await db.ParqForms.IgnoreQueryFilters().CountAsync(p => p.StudentId == enrolled.Id);
            var comorbCount = await db.ComorbidityFlags.IgnoreQueryFilters().CountAsync(c => c.StudentId == enrolled.Id);
            Assert.Equal(0, parqCount);
            Assert.Equal(0, comorbCount);

            // User deactivated, PII anonymized, and all refresh tokens revoked
            Assert.NotNull(studentUserId);
            var userIdValue = studentUserId.Value;
            var user = await db.Users.FirstAsync(u => u.Id == userIdValue);
            Assert.False(user.IsActive);
            Assert.Equal("Titular Anonimizado", user.FullName);
            Assert.Equal($"anonymized-{userIdValue:N}@anonymized.local", user.Email);
            Assert.Null(user.Cpf);
            Assert.Null(user.Rg);
            Assert.Null(user.PhoneWhatsapp);
            Assert.Null(user.AvatarUrl);
            var activeRefreshTokens = await db.RefreshTokens
                .CountAsync(rt => rt.UserId == userIdValue && rt.RevokedAtUtc == null);
            Assert.Equal(0, activeRefreshTokens);

            // Audit logs contain HealthDataPurged and PiiAnonymized with zero PII
            var logs = await db.LgpdAuditLogs.IgnoreQueryFilters()
                .Where(l => l.AcademyId == academy.Id && l.SubjectStudentId == enrolled.Id)
                .ToListAsync();

            Assert.Contains(logs, l => l.Action == LgpdAuditAction.HealthDataPurged);
            Assert.Contains(logs, l => l.Action == LgpdAuditAction.PiiAnonymized);

            // Ensure no PII leaked into any property of LgpdAuditLog
            foreach (var log in logs)
            {
                Assert.DoesNotContain("João", log.PerformedByRole, StringComparison.OrdinalIgnoreCase);
                Assert.DoesNotContain("222.333.444-55", log.PerformedByRole, StringComparison.OrdinalIgnoreCase);
                Assert.DoesNotContain("joao.silva", log.PerformedByRole, StringComparison.OrdinalIgnoreCase);
            }
        }

        // Calling delete again returns 409 ALREADY_ANONYMIZED
        var secondDeleteResp = await adminClient.PostAsync($"/api/lgpd/students/{enrolled.Id}/delete", null);
        Assert.Equal(HttpStatusCode.Conflict, secondDeleteResp.StatusCode);
        var secondErr = await secondDeleteResp.Content.ReadFromJsonAsync<ApiError>();
        Assert.NotNull(secondErr);
        Assert.Equal("ALREADY_ANONYMIZED", secondErr.ErrorCode);
    }

    [Fact]
    public async Task RunRetentionPurge_AutomaticallyAnonymizesInactiveStudentsPastDataRetentionUntil()
    {
        var (academy, _, _) = await SeedAcademyAsync(
            slug: "dojo-lgpd-retention",
            name: "CT LGPD Retention",
            adminEmail: "admin@lgpdretention.test",
            password: "AdminPassword!123");

        var now = DateTime.UtcNow;
        var expiredStudentId = Guid.NewGuid();
        var futureStudentId = Guid.NewGuid();

        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

            var expiredStudent = new Student
            {
                Id = expiredStudentId,
                AcademyId = academy.Id,
                FullName = "Expirado Retenção",
                Cpf = "333.444.555-66",
                BirthDate = new DateOnly(1990, 1, 1),
                Sex = Sex.M,
                Email = "expirado@lgpdretention.test",
                Phone = "(21) 97777-6666",
                Status = StudentStatus.Inactive,
                InactivatedAtUtc = now.AddDays(-1830),
                DataRetentionUntilUtc = now.AddDays(-5)
            };

            var futureStudent = new Student
            {
                Id = futureStudentId,
                AcademyId = academy.Id,
                FullName = "Futuro Retenção",
                Cpf = "444.555.666-77",
                BirthDate = new DateOnly(1991, 2, 2),
                Sex = Sex.F,
                Email = "futuro@lgpdretention.test",
                Phone = "(21) 96666-5555",
                Status = StudentStatus.Inactive,
                InactivatedAtUtc = now.AddDays(-10),
                DataRetentionUntilUtc = now.AddDays(355)
            };

            db.Students.AddRange(expiredStudent, futureStudent);
            db.ParqForms.Add(new ParqForm
            {
                AcademyId = academy.Id,
                StudentId = expiredStudentId,
                Q1HeartBp = true,
                HasPositiveAnswer = true
            });
            await db.SaveChangesAsync();
        }

        int purgedCount;
        using (var scope = _factory.Services.CreateScope())
        {
            var lgpdService = scope.ServiceProvider.GetRequiredService<ILgpdService>();
            purgedCount = await lgpdService.RunRetentionPurgeAsync(now);
        }

        Assert.Equal(1, purgedCount);

        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

            var expiredAfter = await db.Students.IgnoreQueryFilters().FirstAsync(s => s.Id == expiredStudentId);
            Assert.Equal(StudentStatus.Anonymized, expiredAfter.Status);
            Assert.Equal("Titular Anonimizado", expiredAfter.FullName);
            Assert.Null(expiredAfter.Cpf);
            Assert.Null(expiredAfter.Email);
            Assert.Equal(0, await db.ParqForms.IgnoreQueryFilters().CountAsync(p => p.StudentId == expiredStudentId));

            var autoPurgeLogs = await db.LgpdAuditLogs.IgnoreQueryFilters()
                .Where(l => l.SubjectStudentId == expiredStudentId)
                .ToListAsync();
            Assert.Contains(autoPurgeLogs, l => l.Action == LgpdAuditAction.RetentionAutoPurge && l.PerformedByRole == "System");

            var futureAfter = await db.Students.IgnoreQueryFilters().FirstAsync(s => s.Id == futureStudentId);
            Assert.Equal(StudentStatus.Inactive, futureAfter.Status);
            Assert.Equal("Futuro Retenção", futureAfter.FullName);
            Assert.Equal("444.555.666-77", futureAfter.Cpf);
        }
    }

    [Fact]
    public async Task ExportStudentData_AsGuardian_ReturnsDependentJsonPayload_AndLogsAudit()
    {
        var (academy, _, modality) = await SeedAcademyAsync(
            slug: "dojo-lgpd-export",
            name: "CT LGPD Export",
            adminEmail: "admin@lgpdexport.test",
            password: "AdminPassword!123");

        using var publicClient = _factory.CreateClient();
        var enrollResp = await publicClient.PostAsJsonAsync(
            "/api/public/academies/dojo-lgpd-export/enroll",
            new EnrollStudentRequest(
                FullName: "Lucas Menor Export",
                Cpf: "555.666.777-88",
                BirthDate: new DateOnly(2015, 3, 20),
                Sex: Sex.M,
                AvatarUrl: null,
                AddressJson: "{\"city\":\"Niterói\"}",
                Email: null,
                Phone: null,
                Password: null,
                EnrollmentDate: new DateOnly(2026, 11, 27),
                PlanType: PlanType.Trimestral,
                PaymentMethod: PaymentMethodPreference.BoletoBolix,
                ModalityIds: [modality.Id],
                OtherModalityName: null,
                TeacherIds: null,
                Guardian: new GuardianInput(
                    FullName: "Maria Responsavel",
                    Email: "maria.guardian@lgpdexport.test",
                    Cpf: "999.888.777-66",
                    Rg: "12.345.678-9",
                    PhoneWhatsapp: "(21) 95555-4444",
                    Password: "GuardianPassword!123"),
                Parq: new ParqInput(false, true, false, false, false, false, false, false, "Niterói/RJ"),
                LegacyPaperSigned: false,
                WaiverAccepted: true,
                WaiverStudentSignatureBase64: null,
                WaiverGuardianSignatureBase64: $"data:image/png;base64,{SamplePngBase64}",
                LgpdConsentAccepted: true,
                LgpdConsentVersion: "v1.0"));
        Assert.Equal(HttpStatusCode.Created, enrollResp.StatusCode);
        var dependent = await enrollResp.Content.ReadFromJsonAsync<StudentDetailDto>();
        Assert.NotNull(dependent);

        using var adminClient = await CreateAuthenticatedClientAsync(
            "dojo-lgpd-export",
            "admin@lgpdexport.test",
            "AdminPassword!123");

        var comorbResp = await adminClient.PostAsJsonAsync(
            $"/api/students/{dependent.Id}/comorbidities",
            new CreateComorbidityRequest("Alergia a látex", "Usar luvas nitrílicas", "Critical"));
        Assert.Equal(HttpStatusCode.Created, comorbResp.StatusCode);

        using var guardianClient = await CreateAuthenticatedClientAsync(
            "dojo-lgpd-export",
            "maria.guardian@lgpdexport.test",
            "GuardianPassword!123");

        var exportResp = await guardianClient.GetAsync($"/api/lgpd/students/{dependent.Id}/export");
        Assert.Equal(HttpStatusCode.OK, exportResp.StatusCode);

        var payload = await exportResp.Content.ReadFromJsonAsync<LgpdExportDto>();
        Assert.NotNull(payload);
        Assert.Equal(academy.Id, payload.AcademyId);
        Assert.Equal("CT LGPD Export", payload.AcademyName);
        Assert.Equal(dependent.Id, payload.Student.Id);
        Assert.Equal("Lucas Menor Export", payload.Student.FullName);
        Assert.Contains("Jiu-Jitsu", payload.Modalities);
        Assert.Single(payload.ParqForms);
        Assert.True(payload.ParqForms[0].Q2ChestPain);
        Assert.Single(payload.Comorbidities);
        Assert.Equal("Alergia a látex", payload.Comorbidities[0].Title);

        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var exportLog = await db.LgpdAuditLogs.IgnoreQueryFilters()
            .FirstOrDefaultAsync(l =>
                l.AcademyId == academy.Id
                && l.SubjectStudentId == dependent.Id
                && l.Action == LgpdAuditAction.ExportRequested);
        Assert.NotNull(exportLog);
    }

    [Fact]
    public async Task DeleteStudentData_AsUnrelatedMember_Returns403Forbidden()
    {
        await SeedAcademyAsync(
            slug: "dojo-lgpd-forbid",
            name: "CT LGPD Forbid",
            adminEmail: "admin@lgpdforbid.test",
            password: "AdminPassword!123");

        using var publicClient = _factory.CreateClient();

        var targetResp = await publicClient.PostAsJsonAsync(
            "/api/public/academies/dojo-lgpd-forbid/enroll",
            new EnrollStudentRequest(
                FullName: "Aluno Alvo",
                Cpf: "666.777.888-99",
                BirthDate: new DateOnly(1993, 4, 12),
                Sex: Sex.F,
                AvatarUrl: null,
                AddressJson: null,
                Email: "alvo@lgpdforbid.test",
                Phone: null,
                Password: "TargetPassword!123",
                EnrollmentDate: null,
                PlanType: PlanType.Mensal,
                PaymentMethod: PaymentMethodPreference.Pix,
                ModalityIds: null,
                OtherModalityName: null,
                TeacherIds: null,
                Guardian: null,
                Parq: new ParqInput(false, false, false, false, false, false, false, false),
                LegacyPaperSigned: false,
                WaiverAccepted: true,
                WaiverStudentSignatureBase64: null,
                WaiverGuardianSignatureBase64: null,
                LgpdConsentAccepted: true,
                LgpdConsentVersion: "v1.0"));
        Assert.Equal(HttpStatusCode.Created, targetResp.StatusCode);
        var target = await targetResp.Content.ReadFromJsonAsync<StudentDetailDto>();
        Assert.NotNull(target);

        var otherResp = await publicClient.PostAsJsonAsync(
            "/api/public/academies/dojo-lgpd-forbid/enroll",
            new EnrollStudentRequest(
                FullName: "Outro Membro",
                Cpf: "777.888.999-00",
                BirthDate: new DateOnly(1991, 9, 9),
                Sex: Sex.M,
                AvatarUrl: null,
                AddressJson: null,
                Email: "outro@lgpdforbid.test",
                Phone: null,
                Password: "OtherPassword!123",
                EnrollmentDate: null,
                PlanType: PlanType.Mensal,
                PaymentMethod: PaymentMethodPreference.Cash,
                ModalityIds: null,
                OtherModalityName: null,
                TeacherIds: null,
                Guardian: null,
                Parq: new ParqInput(false, false, false, false, false, false, false, false),
                LegacyPaperSigned: false,
                WaiverAccepted: true,
                WaiverStudentSignatureBase64: null,
                WaiverGuardianSignatureBase64: null,
                LgpdConsentAccepted: true,
                LgpdConsentVersion: "v1.0"));
        Assert.Equal(HttpStatusCode.Created, otherResp.StatusCode);

        using var otherClient = await CreateAuthenticatedClientAsync(
            "dojo-lgpd-forbid",
            "outro@lgpdforbid.test",
            "OtherPassword!123");

        var deleteResp = await otherClient.PostAsync($"/api/lgpd/students/{target.Id}/delete", null);
        Assert.Equal(HttpStatusCode.Forbidden, deleteResp.StatusCode);

        var err = await deleteResp.Content.ReadFromJsonAsync<ApiError>();
        Assert.NotNull(err);
        Assert.Equal("FORBIDDEN", err.ErrorCode);
    }

    [Fact]
    public async Task DeleteStudentData_WhenUserIsGuardianOfAnotherNonAnonymizedDependent_KeepsGuardianUserActive()
    {
        var (academy, _, _) = await SeedAcademyAsync(
            slug: "dojo-lgpd-guardian-keep",
            name: "CT LGPD Guardian Keep",
            adminEmail: "admin@lgpdguardian.test",
            password: "AdminPassword!123");

        var guardianUserId = Guid.NewGuid();
        var parentStudentId = Guid.NewGuid();
        var dependentStudentId = Guid.NewGuid();

        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

            var guardianUser = new User
            {
                Id = guardianUserId,
                AcademyId = academy.Id,
                Email = "pai.aluno@lgpdguardian.test",
                PasswordHash = BCrypt.Net.BCrypt.HashPassword("GuardianPass!123"),
                Role = UserRole.Member,
                IsActive = true
            };

            var parentAsStudent = new Student
            {
                Id = parentStudentId,
                AcademyId = academy.Id,
                UserId = guardianUserId,
                FullName = "Pai Aluno",
                Cpf = "888.999.000-11",
                BirthDate = new DateOnly(1985, 6, 1),
                Sex = Sex.M,
                Email = "pai.aluno@lgpdguardian.test",
                Status = StudentStatus.Inactive,
                InactivatedAtUtc = DateTime.UtcNow.AddDays(-1)
            };

            var dependent = new Student
            {
                Id = dependentStudentId,
                AcademyId = academy.Id,
                GuardianUserId = guardianUserId,
                FullName = "Filho Ativo",
                Cpf = "999.000.111-22",
                BirthDate = new DateOnly(2016, 4, 1),
                Sex = Sex.M,
                Status = StudentStatus.Active
            };

            db.Users.Add(guardianUser);
            db.Students.AddRange(parentAsStudent, dependent);
            await db.SaveChangesAsync();
        }

        using var adminClient = await CreateAuthenticatedClientAsync(
            "dojo-lgpd-guardian-keep",
            "admin@lgpdguardian.test",
            "AdminPassword!123");

        var deleteResp = await adminClient.PostAsync($"/api/lgpd/students/{parentStudentId}/delete", null);
        Assert.Equal(HttpStatusCode.NoContent, deleteResp.StatusCode);

        using var verifyScope = _factory.Services.CreateScope();
        var verifyDb = verifyScope.ServiceProvider.GetRequiredService<AppDbContext>();
        var userAfter = await verifyDb.Users.FirstAsync(u => u.Id == guardianUserId);
        Assert.True(userAfter.IsActive, "Guardian user must remain active while another non-anonymized dependent exists.");
    }

    [Fact]
    public async Task DeleteStudentData_MinorClearsGuardianPii_PreservesAdminRole_AndDoesNotDeleteCrossTenantFiles()
    {
        var (academy, admin, _) = await SeedAcademyAsync(
            slug: "dojo-lgpd-complete-erasure",
            name: "CT LGPD Complete",
            adminEmail: "admin@lgpdcomplete.test",
            password: "AdminPassword!123");

        var otherAcademyId = Guid.NewGuid();
        var fileStorage = _factory.Services.GetRequiredService<IFileStorage>();
        var crossTenantKey = await fileStorage.SaveBase64Async(
            $"avatars/{otherAcademyId:N}",
            "other-tenant",
            SamplePngBase64,
            "image/png");

        using var publicClient = _factory.CreateClient();
        var minorResp = await publicClient.PostAsJsonAsync(
            "/api/public/academies/dojo-lgpd-complete-erasure/enroll",
            new EnrollStudentRequest(
                FullName: "Menor Unico LGPD",
                Cpf: null,
                BirthDate: new DateOnly(2015, 6, 10),
                Sex: Sex.F,
                AvatarUrl: crossTenantKey, // cross-tenant key must NOT be deleted
                AddressJson: null,
                Email: null,
                Phone: null,
                Password: null,
                EnrollmentDate: null,
                PlanType: PlanType.Mensal,
                PaymentMethod: PaymentMethodPreference.Pix,
                ModalityIds: null,
                OtherModalityName: null,
                TeacherIds: null,
                Guardian: new GuardianInput(
                    FullName: "Responsavel Apagavel",
                    Rg: "99.888.777-6",
                    Cpf: "123.456.789-01",
                    Email: "resp.apagavel@lgpdcomplete.test",
                    PhoneWhatsapp: "(21) 91111-2222",
                    Password: "GuardianPass!123"),
                Parq: new ParqInput(false, false, false, false, false, false, false, false),
                LegacyPaperSigned: false,
                WaiverAccepted: true,
                WaiverStudentSignatureBase64: null,
                WaiverGuardianSignatureBase64: null,
                LgpdConsentAccepted: true,
                LgpdConsentVersion: "v1.0"));
        Assert.Equal(HttpStatusCode.Created, minorResp.StatusCode);
        var minor = await minorResp.Content.ReadFromJsonAsync<StudentDetailDto>();
        Assert.NotNull(minor);
        Assert.NotNull(minor.GuardianUserId);
        var guardianUserId = minor.GuardianUserId!.Value;

        using var adminClient = await CreateAuthenticatedClientAsync(
            "dojo-lgpd-complete-erasure",
            "admin@lgpdcomplete.test",
            "AdminPassword!123");

        // Enroll Admin as an adult student via Admin endpoint
        var adminStudentResp = await adminClient.PostAsJsonAsync(
            "/api/students",
            new EnrollStudentRequest(
                FullName: "Admin Treinador",
                Cpf: "321.654.987-00",
                BirthDate: new DateOnly(1988, 1, 15),
                Sex: Sex.M,
                AvatarUrl: null,
                AddressJson: null,
                Email: "admin@lgpdcomplete.test",
                Phone: null,
                Password: null,
                EnrollmentDate: null,
                PlanType: PlanType.Mensal,
                PaymentMethod: PaymentMethodPreference.Pix,
                ModalityIds: null,
                OtherModalityName: null,
                TeacherIds: null,
                Guardian: null,
                Parq: new ParqInput(false, false, false, false, false, false, false, false),
                LegacyPaperSigned: true,
                WaiverAccepted: false,
                WaiverStudentSignatureBase64: null,
                WaiverGuardianSignatureBase64: null,
                LgpdConsentAccepted: false,
                LgpdConsentVersion: null));
        Assert.Equal(HttpStatusCode.Created, adminStudentResp.StatusCode);
        var adminStudent = await adminStudentResp.Content.ReadFromJsonAsync<StudentDetailDto>();
        Assert.NotNull(adminStudent);
        Assert.Equal(admin.Id, adminStudent.UserId);

        // Inactivate and delete both
        Assert.Equal(
            HttpStatusCode.OK,
            (await adminClient.PatchAsJsonAsync($"/api/students/{minor.Id}/status", new UpdateStudentStatusRequest("Inactive"))).StatusCode);
        Assert.Equal(
            HttpStatusCode.NoContent,
            (await adminClient.PostAsync($"/api/lgpd/students/{minor.Id}/delete", null)).StatusCode);

        Assert.Equal(
            HttpStatusCode.OK,
            (await adminClient.PatchAsJsonAsync($"/api/students/{adminStudent.Id}/status", new UpdateStudentStatusRequest("Inactive"))).StatusCode);
        Assert.Equal(
            HttpStatusCode.NoContent,
            (await adminClient.PostAsync($"/api/lgpd/students/{adminStudent.Id}/delete", null)).StatusCode);

        // Cross-tenant file must still exist in storage
        Assert.NotNull(await fileStorage.ReadBytesAsync(crossTenantKey));

        using var verifyScope = _factory.Services.CreateScope();
        var verifyDb = verifyScope.ServiceProvider.GetRequiredService<AppDbContext>();

        var minorAfter = await verifyDb.Students.IgnoreQueryFilters().FirstAsync(s => s.Id == minor.Id);
        Assert.Null(minorAfter.GuardianUserId);

        var guardianAfter = await verifyDb.Users.FirstAsync(u => u.Id == guardianUserId);
        Assert.False(guardianAfter.IsActive);
        Assert.Equal("Titular Anonimizado", guardianAfter.FullName);
        Assert.Equal($"anonymized-{guardianUserId:N}@anonymized.local", guardianAfter.Email);
        Assert.Null(guardianAfter.Cpf);
        Assert.Null(guardianAfter.Rg);
        Assert.Null(guardianAfter.PhoneWhatsapp);

        // Admin user must remain active and intact
        var adminAfter = await verifyDb.Users.FirstAsync(u => u.Id == admin.Id);
        Assert.True(adminAfter.IsActive);
        Assert.Equal("admin@lgpdcomplete.test", adminAfter.Email);
    }

    [Fact]
    public async Task AnonymizedStudent_MutatingAndPdfEndpoints_Return409AlreadyAnonymized()
    {
        await SeedAcademyAsync(
            slug: "dojo-lgpd-guards",
            name: "CT LGPD Guards",
            adminEmail: "admin@lgpdguards.test",
            password: "AdminPassword!123");

        using var adminClient = await CreateAuthenticatedClientAsync(
            "dojo-lgpd-guards",
            "admin@lgpdguards.test",
            "AdminPassword!123");

        var enrollResp = await adminClient.PostAsJsonAsync(
            "/api/students",
            new EnrollStudentRequest(
                FullName: "Aluno Guardado",
                Cpf: "111.333.555-77",
                BirthDate: new DateOnly(1990, 5, 5),
                Sex: Sex.M,
                AvatarUrl: null,
                AddressJson: null,
                Email: "guardado@lgpdguards.test",
                Phone: null,
                Password: "StudentPass!123",
                EnrollmentDate: null,
                PlanType: PlanType.Mensal,
                PaymentMethod: PaymentMethodPreference.Pix,
                ModalityIds: null,
                OtherModalityName: null,
                TeacherIds: null,
                Guardian: null,
                Parq: new ParqInput(false, false, false, false, false, false, false, false),
                LegacyPaperSigned: false,
                WaiverAccepted: true,
                WaiverStudentSignatureBase64: null,
                WaiverGuardianSignatureBase64: null,
                LgpdConsentAccepted: true,
                LgpdConsentVersion: "v1.0"));
        Assert.Equal(HttpStatusCode.Created, enrollResp.StatusCode);
        var student = await enrollResp.Content.ReadFromJsonAsync<StudentDetailDto>();
        Assert.NotNull(student);

        Assert.Equal(
            HttpStatusCode.OK,
            (await adminClient.PatchAsJsonAsync($"/api/students/{student.Id}/status", new UpdateStudentStatusRequest("Inactive"))).StatusCode);
        Assert.Equal(
            HttpStatusCode.NoContent,
            (await adminClient.PostAsync($"/api/lgpd/students/{student.Id}/delete", null)).StatusCode);

        var pdfResp = await adminClient.GetAsync($"/api/students/{student.Id}/enrollment-pdf");
        Assert.Equal(HttpStatusCode.Conflict, pdfResp.StatusCode);
        Assert.Equal("ALREADY_ANONYMIZED", (await pdfResp.Content.ReadFromJsonAsync<ApiError>())!.ErrorCode);

        var teachersResp = await adminClient.PutAsJsonAsync(
            $"/api/students/{student.Id}/teachers",
            new UpdateStudentTeachersRequest([]));
        Assert.Equal(HttpStatusCode.Conflict, teachersResp.StatusCode);
        Assert.Equal("ALREADY_ANONYMIZED", (await teachersResp.Content.ReadFromJsonAsync<ApiError>())!.ErrorCode);

        var certResp = await adminClient.PostAsJsonAsync(
            $"/api/students/{student.Id}/medical-certificate",
            new UploadMedicalCertificateRequest(SamplePngBase64, "image/png"));
        Assert.Equal(HttpStatusCode.Conflict, certResp.StatusCode);
        Assert.Equal("ALREADY_ANONYMIZED", (await certResp.Content.ReadFromJsonAsync<ApiError>())!.ErrorCode);

        var reviewResp = await adminClient.PatchAsJsonAsync(
            $"/api/students/{student.Id}/medical-certificate/review",
            new MedicalCertificateReviewRequest("Approved", new DateOnly(2027, 1, 1)));
        Assert.Equal(HttpStatusCode.Conflict, reviewResp.StatusCode);
        Assert.Equal("ALREADY_ANONYMIZED", (await reviewResp.Content.ReadFromJsonAsync<ApiError>())!.ErrorCode);

        var createComorbResp = await adminClient.PostAsJsonAsync(
            $"/api/students/{student.Id}/comorbidities",
            new CreateComorbidityRequest("Lesão", null, "Info"));
        Assert.Equal(HttpStatusCode.Conflict, createComorbResp.StatusCode);
        Assert.Equal("ALREADY_ANONYMIZED", (await createComorbResp.Content.ReadFromJsonAsync<ApiError>())!.ErrorCode);

        var dummyFlagId = Guid.NewGuid();
        var updateComorbResp = await adminClient.PutAsJsonAsync(
            $"/api/students/{student.Id}/comorbidities/{dummyFlagId}",
            new UpdateComorbidityRequest("Lesão", null, "Info", true));
        Assert.Equal(HttpStatusCode.Conflict, updateComorbResp.StatusCode);
        Assert.Equal("ALREADY_ANONYMIZED", (await updateComorbResp.Content.ReadFromJsonAsync<ApiError>())!.ErrorCode);

        var deleteComorbResp = await adminClient.DeleteAsync(
            $"/api/students/{student.Id}/comorbidities/{dummyFlagId}");
        Assert.Equal(HttpStatusCode.Conflict, deleteComorbResp.StatusCode);
        Assert.Equal("ALREADY_ANONYMIZED", (await deleteComorbResp.Content.ReadFromJsonAsync<ApiError>())!.ErrorCode);
    }

    [Fact]
    public async Task DeleteStudentData_RedactsNotificationLogPhones_AndCancelsOpenBilling()
    {
        var (academy, _, _) = await SeedAcademyAsync(
            slug: "dojo-lgpd-notif-redact",
            name: "CT LGPD Notif Redact",
            adminEmail: "admin@lgpdredact.test",
            password: "AdminPassword!123");

        var studentId = Guid.NewGuid();
        var planId = Guid.NewGuid();
        var subId = Guid.NewGuid();
        var invoiceId = Guid.NewGuid();
        var logId = Guid.NewGuid();

        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

            var student = new Student
            {
                Id = studentId,
                AcademyId = academy.Id,
                FullName = "Aluno Notificado LGPD",
                Cpf = "123.321.123-45",
                BirthDate = new DateOnly(1994, 6, 15),
                Sex = Sex.M,
                Email = "notificado@lgpdredact.test",
                Phone = "+5521987654321",
                Status = StudentStatus.Inactive,
                InactivatedAtUtc = DateTime.UtcNow.AddDays(-2)
            };

            var plan = new Plan
            {
                Id = planId,
                AcademyId = academy.Id,
                Name = "Plano LGPD",
                PlanType = PlanType.Mensal,
                AmountCents = 20000,
                IsActive = true
            };

            var subscription = new Subscription
            {
                Id = subId,
                AcademyId = academy.Id,
                StudentId = studentId,
                PlanId = planId,
                PaymentMethod = PaymentMethodPreference.Pix,
                AmountCents = 20000,
                DueDay = 10,
                Status = SubscriptionStatus.Active
            };

            var invoice = new Invoice
            {
                Id = invoiceId,
                AcademyId = academy.Id,
                StudentId = studentId,
                SubscriptionId = subId,
                ExternalChargeId = $"chg_lgpd_{Guid.NewGuid():N}",
                AmountCents = 20000,
                DueDate = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(5)),
                Status = InvoiceStatus.Pending
            };

            var notificationLog = new NotificationLog
            {
                Id = logId,
                AcademyId = academy.Id,
                InvoiceId = invoiceId,
                RecipientPhone = "+5521987654321",
                TriggerType = NotificationTriggerType.BeforeDue,
                ExternalMessageId = $"wamid.lgpd.{Guid.NewGuid():N}",
                Status = NotificationStatus.Sent,
                SentAtUtc = DateTime.UtcNow
            };

            db.Students.Add(student);
            db.Plans.Add(plan);
            db.Subscriptions.Add(subscription);
            db.Invoices.Add(invoice);
            db.NotificationLogs.Add(notificationLog);
            await db.SaveChangesAsync();
        }

        using var adminClient = await CreateAuthenticatedClientAsync(
            "dojo-lgpd-notif-redact",
            "admin@lgpdredact.test",
            "AdminPassword!123");

        var deleteResp = await adminClient.PostAsync($"/api/lgpd/students/{studentId}/delete", null);
        Assert.Equal(HttpStatusCode.NoContent, deleteResp.StatusCode);

        using var verifyScope = _factory.Services.CreateScope();
        var verifyDb = verifyScope.ServiceProvider.GetRequiredService<AppDbContext>();

        var redactedLog = await verifyDb.NotificationLogs.IgnoreQueryFilters().SingleAsync(l => l.Id == logId);
        Assert.Equal("[ANONIMIZADO]", redactedLog.RecipientPhone);

        var canceledSub = await verifyDb.Subscriptions.IgnoreQueryFilters().SingleAsync(s => s.Id == subId);
        Assert.Equal(SubscriptionStatus.Canceled, canceledSub.Status);

        var canceledInvoice = await verifyDb.Invoices.IgnoreQueryFilters().SingleAsync(i => i.Id == invoiceId);
        Assert.Equal(InvoiceStatus.Canceled, canceledInvoice.Status);
    }
}
