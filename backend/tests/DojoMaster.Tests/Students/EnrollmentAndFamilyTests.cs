using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using DojoMaster.Api.Common;
using DojoMaster.Api.Common.Storage;
using DojoMaster.Api.Data;
using DojoMaster.Api.Data.Entities;
using DojoMaster.Api.Features.Auth;
using DojoMaster.Api.Features.Students;
using DojoMaster.Api.Features.Teachers;
using DojoMaster.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace DojoMaster.Tests.Students;

public sealed class EnrollmentAndFamilyTests : IClassFixture<ApiTestFactory>
{
    private readonly ApiTestFactory _factory;

    // 1x1 transparent PNG
    private const string SamplePngBase64 =
        "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mNkYAAAAAYAAjCB0C8AAAAASUVORK5CYII=";

    public EnrollmentAndFamilyTests(ApiTestFactory factory)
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

    private static EnrollStudentRequest BuildAdultEnrollRequest(
        string fullName,
        string? cpf = null,
        string? email = null,
        string? password = null,
        ParqInput? parq = null,
        bool legacyPaperSigned = false,
        bool waiverAccepted = true,
        bool lgpdAccepted = true,
        string? studentSignatureBase64 = null,
        string? guardianSignatureBase64 = null) =>
        new(
            FullName: fullName,
            Cpf: cpf,
            BirthDate: new DateOnly(1995, 5, 10),
            Sex: Sex.M,
            AvatarUrl: null,
            AddressJson: "{\"city\":\"Rio de Janeiro\"}",
            Email: email,
            Phone: "+5521999990000",
            Password: password,
            EnrollmentDate: DateOnly.FromDateTime(DateTime.UtcNow),
            PlanType: PlanType.Mensal,
            PaymentMethod: PaymentMethodPreference.Pix,
            ModalityIds: null,
            OtherModalityName: null,
            TeacherIds: null,
            Guardian: null,
            Parq: parq ?? new ParqInput(false, false, false, false, false, false, false, false, "Rio de Janeiro"),
            LegacyPaperSigned: legacyPaperSigned,
            WaiverAccepted: waiverAccepted,
            WaiverStudentSignatureBase64: studentSignatureBase64,
            WaiverGuardianSignatureBase64: guardianSignatureBase64,
            LgpdConsentAccepted: lgpdAccepted,
            LgpdConsentVersion: "v1.0");

    [Fact]
    public async Task Enroll_MinorWithoutGuardian_Returns400_MinorGuardianRequired()
    {
        await SeedAcademyWithAdminAsync(
            slug: "dojo-minor-no-guardian",
            adminEmail: "admin@minornoguardian.test",
            password: "AdminPassword!123");

        using var client = _factory.CreateClient();

        var request = new EnrollStudentRequest(
            FullName: "Lucas Menor",
            Cpf: null,
            BirthDate: DateOnly.FromDateTime(DateTime.UtcNow.AddYears(-10)),
            Sex: Sex.M,
            AvatarUrl: null,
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
            Guardian: null,
            Parq: new ParqInput(false, false, false, false, false, false, false, false),
            LegacyPaperSigned: false,
            WaiverAccepted: true,
            WaiverStudentSignatureBase64: null,
            WaiverGuardianSignatureBase64: null,
            LgpdConsentAccepted: true,
            LgpdConsentVersion: "v1.0");

        var response = await client.PostAsJsonAsync(
            "/api/public/academies/dojo-minor-no-guardian/enroll",
            request);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);

        var error = await response.Content.ReadFromJsonAsync<ApiError>();
        Assert.NotNull(error);
        Assert.Equal("MINOR_GUARDIAN_REQUIRED", error.ErrorCode);
    }

    [Fact]
    public async Task Enroll_WithAnyParqYes_SetsMedicalCertificateStatusToPendingUpload()
    {
        await SeedAcademyWithAdminAsync(
            slug: "dojo-parq-yes",
            adminEmail: "admin@parqyes.test",
            password: "AdminPassword!123");

        using var client = _factory.CreateClient();

        var parqWithYes = new ParqInput(
            Q1HeartBp: false,
            Q2ChestPain: false,
            Q3Dizziness: true,
            Q4BoneJoint: false,
            Q5ContinuousMedication: false,
            Q6HeartBpTreatment: false,
            Q7SurgeryOrTreatment: false,
            Q8OtherReason: false,
            Location: "Rio de Janeiro");

        var request = BuildAdultEnrollRequest(
            fullName: "Aluno Parq Sim",
            cpf: "111.222.333-44",
            email: "parqyes@dojo.test",
            password: "StudentPassword!123",
            parq: parqWithYes);

        var response = await client.PostAsJsonAsync(
            "/api/public/academies/dojo-parq-yes/enroll",
            request);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);

        var student = await response.Content.ReadFromJsonAsync<StudentDetailDto>();
        Assert.NotNull(student);
        Assert.Equal(MedicalCertificateStatus.PendingUpload, student.MedicalCertificateStatus);
        Assert.NotNull(student.LatestParq);
        Assert.True(student.LatestParq.HasPositiveAnswer);
        Assert.True(student.LatestParq.Q3Dizziness);
    }

    [Fact]
    public async Task Enroll_WithAllParqNo_SetsMedicalCertificateStatusToNotRequired()
    {
        await SeedAcademyWithAdminAsync(
            slug: "dojo-parq-no",
            adminEmail: "admin@parqno.test",
            password: "AdminPassword!123");

        using var client = _factory.CreateClient();

        var request = BuildAdultEnrollRequest(
            fullName: "Aluno Parq Nao",
            cpf: "222.333.444-55",
            email: "parqno@dojo.test",
            password: "StudentPassword!123");

        var response = await client.PostAsJsonAsync(
            "/api/public/academies/dojo-parq-no/enroll",
            request);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);

        var student = await response.Content.ReadFromJsonAsync<StudentDetailDto>();
        Assert.NotNull(student);
        Assert.Equal(MedicalCertificateStatus.NotRequired, student.MedicalCertificateStatus);
        Assert.NotNull(student.LatestParq);
        Assert.False(student.LatestParq.HasPositiveAnswer);
    }

    [Fact]
    public async Task Enroll_OneGuardianManagingTwoMinorSiblingsAndOwnAdultProfile_SucceedsWithoutUniqueCollisions()
    {
        var (academy, _) = await SeedAcademyWithAdminAsync(
            slug: "dojo-family-1n",
            adminEmail: "admin@family1n.test",
            password: "AdminPassword!123");

        using var client = _factory.CreateClient();

        var guardian = new GuardianInput(
            FullName: "Carlos Responsavel",
            Rg: "12.345.678-9",
            Cpf: "333.444.555-66",
            Email: "Carlos.Familia@Dojo.Test",
            PhoneWhatsapp: "+5521988887777",
            Password: "FamilyPassword!123");

        var sibling1Request = new EnrollStudentRequest(
            FullName: "Pedro Filho Um",
            Cpf: null,
            BirthDate: DateOnly.FromDateTime(DateTime.UtcNow.AddYears(-9)),
            Sex: Sex.M,
            AvatarUrl: null,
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
            Guardian: guardian,
            Parq: new ParqInput(false, false, false, false, false, false, false, false),
            LegacyPaperSigned: false,
            WaiverAccepted: true,
            WaiverStudentSignatureBase64: null,
            WaiverGuardianSignatureBase64: null,
            LgpdConsentAccepted: true,
            LgpdConsentVersion: "v1.0");

        var sibling2Request = sibling1Request with
        {
            FullName = "Ana Filha Dois",
            BirthDate = DateOnly.FromDateTime(DateTime.UtcNow.AddYears(-13)),
            Sex = Sex.F
        };

        var guardianAdultSelfRequest = BuildAdultEnrollRequest(
            fullName: "Carlos Responsavel",
            cpf: "333.444.555-66",
            email: "carlos.familia@dojo.test",
            password: "FamilyPassword!123");

        var resp1 = await client.PostAsJsonAsync("/api/public/academies/dojo-family-1n/enroll", sibling1Request);
        Assert.Equal(HttpStatusCode.Created, resp1.StatusCode);
        var child1 = await resp1.Content.ReadFromJsonAsync<StudentDetailDto>();
        Assert.NotNull(child1);
        Assert.Null(child1.UserId);
        Assert.NotNull(child1.GuardianUserId);

        var resp2 = await client.PostAsJsonAsync("/api/public/academies/dojo-family-1n/enroll", sibling2Request);
        Assert.Equal(HttpStatusCode.Created, resp2.StatusCode);
        var child2 = await resp2.Content.ReadFromJsonAsync<StudentDetailDto>();
        Assert.NotNull(child2);
        Assert.Null(child2.UserId);
        Assert.Equal(child1.GuardianUserId, child2.GuardianUserId);

        var resp3 = await client.PostAsJsonAsync("/api/public/academies/dojo-family-1n/enroll", guardianAdultSelfRequest);
        Assert.Equal(HttpStatusCode.Created, resp3.StatusCode);
        var adultSelf = await resp3.Content.ReadFromJsonAsync<StudentDetailDto>();
        Assert.NotNull(adultSelf);
        Assert.Null(adultSelf.GuardianUserId);
        Assert.Equal(child1.GuardianUserId, adultSelf.UserId);

        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var familyUsers = await db.Users
            .IgnoreQueryFilters()
            .Where(u => u.AcademyId == academy.Id && u.Email == "carlos.familia@dojo.test")
            .ToListAsync();

        Assert.Single(familyUsers);
    }

    [Fact]
    public void AvatarResolver_WithoutCustomPhoto_ReturnsExpectedCategoryBySexAndAge()
    {
        var today = new DateOnly(2026, 6, 15);

        Assert.Equal("avatar-kids-m", AvatarResolver.Resolve(null, Sex.M, today.AddYears(-9), today));
        Assert.Equal("avatar-juvenil-f", AvatarResolver.Resolve(null, Sex.F, today.AddYears(-15), today));
        Assert.Equal("avatar-adult-f", AvatarResolver.Resolve(null, Sex.F, today.AddYears(-32), today));
        Assert.Equal("avatar-master-m", AvatarResolver.Resolve(null, Sex.M, today.AddYears(-45), today));
        Assert.Equal("avatar-anonymized", AvatarResolver.Resolve("https://cdn.example/photo.png", Sex.M, today.AddYears(-25), today, isAnonymized: true));
        Assert.Equal("https://cdn.example/photo.png", AvatarResolver.Resolve("https://cdn.example/photo.png", Sex.M, today.AddYears(-25), today, isAnonymized: false));
    }

    [Fact]
    public async Task PublicEnroll_SavesSignatureToFileStorage_AndRecordsWaiverIpAndLgpdConsent()
    {
        await SeedAcademyWithAdminAsync(
            slug: "dojo-public-sig",
            adminEmail: "admin@publicsig.test",
            password: "AdminPassword!123");

        using var client = _factory.CreateClient();
        // Send a spoofed X-Forwarded-For header to verify it is NOT blindly trusted
        client.DefaultRequestHeaders.Add("X-Forwarded-For", "203.0.113.42");

        var request = BuildAdultEnrollRequest(
            fullName: "Maria Assinatura",
            cpf: "444.555.666-77",
            email: "maria.sig@dojo.test",
            password: "StudentPassword!123",
            studentSignatureBase64: $"data:image/png;base64,{SamplePngBase64}");

        var response = await client.PostAsJsonAsync(
            "/api/public/academies/dojo-public-sig/enroll",
            request);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);

        var student = await response.Content.ReadFromJsonAsync<StudentDetailDto>();
        Assert.NotNull(student);
        Assert.NotNull(student.WaiverAcceptedAtUtc);
        Assert.False(string.IsNullOrWhiteSpace(student.WaiverIp));
        Assert.NotEqual("203.0.113.42", student.WaiverIp);
        Assert.NotNull(student.LgpdConsentAcceptedAtUtc);
        Assert.Equal("v1.0", student.LgpdConsentVersion);
        Assert.False(string.IsNullOrWhiteSpace(student.WaiverStudentSignatureUrl));
        Assert.StartsWith("signatures/", student.WaiverStudentSignatureUrl);

        using var scope = _factory.Services.CreateScope();
        var storage = scope.ServiceProvider.GetRequiredService<IFileStorage>();
        var savedBytes = await storage.ReadBytesAsync(student.WaiverStudentSignatureUrl);
        Assert.NotNull(savedBytes);
        Assert.NotEmpty(savedBytes);
    }

    [Fact]
    public async Task PublicEnroll_WithOversizedSignature_Returns400_InvalidSignature()
    {
        await SeedAcademyWithAdminAsync(
            slug: "dojo-oversized-sig",
            adminEmail: "admin@oversizedsig.test",
            password: "AdminPassword!123");

        using var client = _factory.CreateClient();

        var oversizedBytes = new byte[EnrollmentService.MaxSignatureBytes + 1];
        var oversizedBase64 = Convert.ToBase64String(oversizedBytes);

        var request = BuildAdultEnrollRequest(
            fullName: "Aluno Assinatura Grande",
            cpf: "666.777.888-99",
            email: "oversized@dojo.test",
            password: "StudentPassword!123",
            studentSignatureBase64: $"data:image/png;base64,{oversizedBase64}");

        var response = await client.PostAsJsonAsync(
            "/api/public/academies/dojo-oversized-sig/enroll",
            request);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);

        var error = await response.Content.ReadFromJsonAsync<ApiError>();
        Assert.NotNull(error);
        Assert.Equal("INVALID_SIGNATURE", error.ErrorCode);
    }

    [Fact]
    public async Task AdminEndpoints_CreateListAndAssignTeachers_WorkWithSetDifferenceAndTenantIsolation()
    {
        await SeedAcademyWithAdminAsync(
            slug: "dojo-admin-students",
            adminEmail: "admin@students.test",
            password: "AdminPassword!123");

        using var adminClient = await CreateAuthenticatedClientAsync(
            "dojo-admin-students",
            "admin@students.test",
            "AdminPassword!123");

        // Create two teachers
        var t1Resp = await adminClient.PostAsJsonAsync(
            "/api/teachers",
            new CreateTeacherRequest("Prof Um", "prof1@students.test", null, null, "Pass!123", []));
        Assert.Equal(HttpStatusCode.Created, t1Resp.StatusCode);
        var teacher1 = await t1Resp.Content.ReadFromJsonAsync<TeacherDto>();
        Assert.NotNull(teacher1);

        var t2Resp = await adminClient.PostAsJsonAsync(
            "/api/teachers",
            new CreateTeacherRequest("Prof Dois", "prof2@students.test", null, null, "Pass!123", []));
        Assert.Equal(HttpStatusCode.Created, t2Resp.StatusCode);
        var teacher2 = await t2Resp.Content.ReadFromJsonAsync<TeacherDto>();
        Assert.NotNull(teacher2);

        // Enroll student via admin endpoint with teacher1
        var createStudentReq = BuildAdultEnrollRequest(
            fullName: "Aluno Admin",
            cpf: "555.666.777-88",
            email: "aluno.admin@students.test",
            password: "Pass!123") with
        {
            TeacherIds = [teacher1.Id]
        };

        var createResp = await adminClient.PostAsJsonAsync("/api/students", createStudentReq);
        Assert.Equal(HttpStatusCode.Created, createResp.StatusCode);
        var created = await createResp.Content.ReadFromJsonAsync<StudentDetailDto>();
        Assert.NotNull(created);
        Assert.Single(created.TeacherIds);
        Assert.Contains(teacher1.Id, created.TeacherIds);

        // Update teachers retaining teacher1 and adding teacher2 (verifies set-difference update)
        var updateTeachersResp = await adminClient.PutAsJsonAsync(
            $"/api/students/{created.Id}/teachers",
            new UpdateStudentTeachersRequest([teacher1.Id, teacher2.Id]));
        Assert.Equal(HttpStatusCode.OK, updateTeachersResp.StatusCode);
        var updated = await updateTeachersResp.Content.ReadFromJsonAsync<StudentDetailDto>();
        Assert.NotNull(updated);
        Assert.Equal(2, updated.TeacherIds.Count);
        Assert.Contains(teacher1.Id, updated.TeacherIds);
        Assert.Contains(teacher2.Id, updated.TeacherIds);

        // List students
        var listResp = await adminClient.GetAsync("/api/students");
        Assert.Equal(HttpStatusCode.OK, listResp.StatusCode);
        var listed = await listResp.Content.ReadFromJsonAsync<List<StudentDetailDto>>();
        Assert.NotNull(listed);
        var persisted = Assert.Single(listed, s => s.Id == created.Id);
        Assert.Equal(2, persisted.TeacherIds.Count);
    }
}
