using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using DojoMaster.Api.Common;
using DojoMaster.Api.Common.Storage;
using DojoMaster.Api.Data;
using DojoMaster.Api.Data.Entities;
using DojoMaster.Api.Features.Auth;
using DojoMaster.Api.Features.Comorbidities;
using DojoMaster.Api.Features.Students;
using DojoMaster.Api.Features.Teachers;
using DojoMaster.Tests.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace DojoMaster.Tests.Comorbidities;

public sealed class ComorbidityAndIsolationTests : IClassFixture<ApiTestFactory>
{
    private readonly ApiTestFactory _factory;

    // Minimal valid PDF header bytes encoded as base64 ("%PDF-1.4\n")
    private const string SamplePdfBase64 = "JVBERi0xLjQK";

    public ComorbidityAndIsolationTests(ApiTestFactory factory)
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
        IReadOnlyList<Guid>? teacherIds = null,
        IReadOnlyList<Guid>? modalityIds = null,
        ParqInput? parq = null) =>
        new(
            FullName: fullName,
            Cpf: cpf,
            BirthDate: new DateOnly(1992, 4, 15),
            Sex: Sex.M,
            AvatarUrl: null,
            AddressJson: "{\"city\":\"Rio de Janeiro\"}",
            Email: email,
            Phone: "+5521999990000",
            Password: password,
            EnrollmentDate: DateOnly.FromDateTime(DateTime.UtcNow),
            PlanType: PlanType.Mensal,
            PaymentMethod: PaymentMethodPreference.Pix,
            ModalityIds: modalityIds,
            OtherModalityName: null,
            TeacherIds: teacherIds,
            Guardian: null,
            Parq: parq ?? new ParqInput(false, false, false, false, false, false, false, false, "Rio de Janeiro"),
            LegacyPaperSigned: false,
            WaiverAccepted: true,
            WaiverStudentSignatureBase64: null,
            WaiverGuardianSignatureBase64: null,
            LgpdConsentAccepted: true,
            LgpdConsentVersion: "v1.0");

    [Fact]
    public async Task AddComorbidity_AsAssignedTeacher_CreatesHighlightedFlag()
    {
        const string slug = "dojo-comorbidity-add";
        await SeedAcademyWithAdminAsync(slug, "admin@comorb.test", "AdminPassword!123");

        using var adminClient = await CreateAuthenticatedClientAsync(slug, "admin@comorb.test", "AdminPassword!123");

        var teacherResp = await adminClient.PostAsJsonAsync(
            "/api/teachers",
            new CreateTeacherRequest("Mestre Carlos", "carlos@comorb.test", null, null, "Teacher!123", []));
        Assert.Equal(HttpStatusCode.Created, teacherResp.StatusCode);
        var teacher = await teacherResp.Content.ReadFromJsonAsync<TeacherDto>();
        Assert.NotNull(teacher);

        var studentResp = await adminClient.PostAsJsonAsync(
            "/api/students",
            BuildAdultEnrollRequest(
                fullName: "Aluno Asma",
                cpf: "101.202.303-40",
                email: "asma@comorb.test",
                password: "Student!123",
                teacherIds: [teacher.Id]));
        Assert.Equal(HttpStatusCode.Created, studentResp.StatusCode);
        var student = await studentResp.Content.ReadFromJsonAsync<StudentDetailDto>();
        Assert.NotNull(student);

        using var teacherClient = await CreateAuthenticatedClientAsync(slug, "carlos@comorb.test", "Teacher!123");

        var createFlagResp = await teacherClient.PostAsJsonAsync(
            $"/api/students/{student.Id}/comorbidities",
            new CreateComorbidityRequest(
                Title: "Asma grave induzida por exercício",
                Description: "Manter bombinha de resgate próxima ao tatame.",
                Severity: "Critical"));

        Assert.Equal(HttpStatusCode.Created, createFlagResp.StatusCode);

        var flag = await createFlagResp.Content.ReadFromJsonAsync<ComorbidityFlagDto>();
        Assert.NotNull(flag);
        Assert.Equal(student.Id, flag.StudentId);
        Assert.Equal("Critical", flag.Severity);
        Assert.True(flag.IsActive);

        var listResp = await teacherClient.GetAsync("/api/teacher/students?hasComorbidity=true");
        Assert.Equal(HttpStatusCode.OK, listResp.StatusCode);

        var teacherStudents = await listResp.Content.ReadFromJsonAsync<List<StudentDetailDto>>();
        Assert.NotNull(teacherStudents);
        var found = Assert.Single(teacherStudents, s => s.Id == student.Id);
        Assert.NotNull(found.ComorbidityFlags);
        var foundFlag = Assert.Single(found.ComorbidityFlags);
        Assert.Equal(flag.Id, foundFlag.Id);
        Assert.Equal("Critical", foundFlag.Severity);
    }

    [Fact]
    public async Task GetStudentDetail_AsUnassignedTeacher_Returns403Forbidden()
    {
        const string slug = "dojo-teacher-isolation";
        await SeedAcademyWithAdminAsync(slug, "admin@isolation.test", "AdminPassword!123");

        using var adminClient = await CreateAuthenticatedClientAsync(slug, "admin@isolation.test", "AdminPassword!123");

        var assignedResp = await adminClient.PostAsJsonAsync(
            "/api/teachers",
            new CreateTeacherRequest("Prof Vinculado", "vinculado@isolation.test", null, null, "Teacher!123", []));
        var assignedTeacher = await assignedResp.Content.ReadFromJsonAsync<TeacherDto>();
        Assert.NotNull(assignedTeacher);

        var unassignedResp = await adminClient.PostAsJsonAsync(
            "/api/teachers",
            new CreateTeacherRequest("Prof Nao Vinculado", "naovinculado@isolation.test", null, null, "Teacher!123", []));
        var unassignedTeacher = await unassignedResp.Content.ReadFromJsonAsync<TeacherDto>();
        Assert.NotNull(unassignedTeacher);

        var studentResp = await adminClient.PostAsJsonAsync(
            "/api/students",
            BuildAdultEnrollRequest(
                fullName: "Aluno Exclusivo",
                cpf: "202.303.404-50",
                email: "exclusivo@isolation.test",
                password: "Student!123",
                teacherIds: [assignedTeacher.Id]));
        var student = await studentResp.Content.ReadFromJsonAsync<StudentDetailDto>();
        Assert.NotNull(student);

        using var unassignedClient = await CreateAuthenticatedClientAsync(slug, "naovinculado@isolation.test", "Teacher!123");

        var detailResp = await unassignedClient.GetAsync($"/api/students/{student.Id}");
        Assert.Equal(HttpStatusCode.Forbidden, detailResp.StatusCode);
        var detailError = await detailResp.Content.ReadFromJsonAsync<ApiError>();
        Assert.NotNull(detailError);
        Assert.Equal("FORBIDDEN", detailError.ErrorCode);

        var comorbResp = await unassignedClient.PostAsJsonAsync(
            $"/api/students/{student.Id}/comorbidities",
            new CreateComorbidityRequest("Lesão no joelho", null, "Attention"));
        Assert.Equal(HttpStatusCode.Forbidden, comorbResp.StatusCode);
        var comorbError = await comorbResp.Content.ReadFromJsonAsync<ApiError>();
        Assert.NotNull(comorbError);
        Assert.Equal("FORBIDDEN", comorbError.ErrorCode);
    }

    [Fact]
    public async Task GetStudentDetail_AcrossTenants_Returns404NotFound()
    {
        const string slugA = "dojo-tenant-a-detail";
        const string slugB = "dojo-tenant-b-detail";

        await SeedAcademyWithAdminAsync(slugA, "admin@tenanta.test", "AdminPassword!123");
        await SeedAcademyWithAdminAsync(slugB, "admin@tenantb.test", "AdminPassword!123");

        using var adminA = await CreateAuthenticatedClientAsync(slugA, "admin@tenanta.test", "AdminPassword!123");
        using var adminB = await CreateAuthenticatedClientAsync(slugB, "admin@tenantb.test", "AdminPassword!123");

        var studentResp = await adminA.PostAsJsonAsync(
            "/api/students",
            BuildAdultEnrollRequest(
                fullName: "Aluno Academia A",
                cpf: "303.404.505-60",
                email: "alunoa@tenanta.test",
                password: "Student!123"));
        var studentA = await studentResp.Content.ReadFromJsonAsync<StudentDetailDto>();
        Assert.NotNull(studentA);

        var teacherBResp = await adminB.PostAsJsonAsync(
            "/api/teachers",
            new CreateTeacherRequest("Prof Academia B", "profb@tenantb.test", null, null, "Teacher!123", []));
        Assert.Equal(HttpStatusCode.Created, teacherBResp.StatusCode);

        using var teacherB = await CreateAuthenticatedClientAsync(slugB, "profb@tenantb.test", "Teacher!123");

        var adminBDetailResp = await adminB.GetAsync($"/api/students/{studentA.Id}");
        Assert.Equal(HttpStatusCode.NotFound, adminBDetailResp.StatusCode);
        var adminBError = await adminBDetailResp.Content.ReadFromJsonAsync<ApiError>();
        Assert.NotNull(adminBError);
        Assert.Equal("STUDENT_NOT_FOUND", adminBError.ErrorCode);

        var teacherBDetailResp = await teacherB.GetAsync($"/api/students/{studentA.Id}");
        Assert.Equal(HttpStatusCode.NotFound, teacherBDetailResp.StatusCode);
        var teacherBError = await teacherBDetailResp.Content.ReadFromJsonAsync<ApiError>();
        Assert.NotNull(teacherBError);
        Assert.Equal("STUDENT_NOT_FOUND", teacherBError.ErrorCode);
    }

    [Fact]
    public async Task MedicalCertificateUpload_TransitionsToPendingReview_ThenAdminApproves()
    {
        const string slug = "dojo-med-cert-flow";
        await SeedAcademyWithAdminAsync(slug, "admin@medcert.test", "AdminPassword!123");

        using var adminClient = await CreateAuthenticatedClientAsync(slug, "admin@medcert.test", "AdminPassword!123");

        var parqYes = new ParqInput(
            Q1HeartBp: true,
            Q2ChestPain: false,
            Q3Dizziness: false,
            Q4BoneJoint: false,
            Q5ContinuousMedication: false,
            Q6HeartBpTreatment: false,
            Q7SurgeryOrTreatment: false,
            Q8OtherReason: false,
            Location: "São Paulo");

        var studentResp = await adminClient.PostAsJsonAsync(
            "/api/students",
            BuildAdultEnrollRequest(
                fullName: "Aluno Atestado",
                cpf: "404.505.606-70",
                email: "atestado@medcert.test",
                password: "Student!123",
                parq: parqYes));
        Assert.Equal(HttpStatusCode.Created, studentResp.StatusCode);
        var student = await studentResp.Content.ReadFromJsonAsync<StudentDetailDto>();
        Assert.NotNull(student);
        Assert.Equal(MedicalCertificateStatus.PendingUpload, student.MedicalCertificateStatus);

        using var memberClient = await CreateAuthenticatedClientAsync(slug, "atestado@medcert.test", "Student!123");

        var uploadResp = await memberClient.PostAsJsonAsync(
            $"/api/students/{student.Id}/medical-certificate",
            new UploadMedicalCertificateRequest(
                FileBase64: $"data:application/pdf;base64,{SamplePdfBase64}",
                ContentType: "application/pdf"));

        Assert.Equal(HttpStatusCode.OK, uploadResp.StatusCode);
        var uploaded = await uploadResp.Content.ReadFromJsonAsync<StudentDetailDto>();
        Assert.NotNull(uploaded);
        Assert.Equal(MedicalCertificateStatus.PendingReview, uploaded.MedicalCertificateStatus);
        Assert.False(string.IsNullOrWhiteSpace(uploaded.MedicalCertificateUrl));
        Assert.StartsWith("medical-certificates/", uploaded.MedicalCertificateUrl);
        Assert.False(string.IsNullOrWhiteSpace(uploaded.MedicalCertificatePresignedUrl));

        var validUntil = DateOnly.FromDateTime(DateTime.UtcNow.AddMonths(6));
        var reviewResp = await adminClient.PatchAsJsonAsync(
            $"/api/students/{student.Id}/medical-certificate/review",
            new MedicalCertificateReviewRequest("Approved", validUntil));

        Assert.Equal(HttpStatusCode.OK, reviewResp.StatusCode);
        var reviewed = await reviewResp.Content.ReadFromJsonAsync<StudentDetailDto>();
        Assert.NotNull(reviewed);
        Assert.Equal(MedicalCertificateStatus.Approved, reviewed.MedicalCertificateStatus);
        Assert.Equal(validUntil, reviewed.MedicalCertificateValidUntil);

        // Verify persisted on GET /api/students/{id}
        var detailResp = await memberClient.GetAsync($"/api/students/{student.Id}");
        Assert.Equal(HttpStatusCode.OK, detailResp.StatusCode);
        var detail = await detailResp.Content.ReadFromJsonAsync<StudentDetailDto>();
        Assert.NotNull(detail);
        Assert.Equal(MedicalCertificateStatus.Approved, detail.MedicalCertificateStatus);
        Assert.Equal(validUntil, detail.MedicalCertificateValidUntil);
        Assert.False(string.IsNullOrWhiteSpace(detail.MedicalCertificatePresignedUrl));
    }

    [Fact]
    public async Task GetMyProfiles_AsGuardianWhoAlsoTrains_ReturnsSelfAndAllDependentsWithAssignedTeachers()
    {
        const string slug = "dojo-family-profiles";
        await SeedAcademyWithAdminAsync(slug, "admin@profiles.test", "AdminPassword!123");

        using var adminClient = await CreateAuthenticatedClientAsync(slug, "admin@profiles.test", "AdminPassword!123");

        var t1Resp = await adminClient.PostAsJsonAsync(
            "/api/teachers",
            new CreateTeacherRequest("Sensei Kids", "senseikids@profiles.test", null, null, "Teacher!123", []));
        var senseiKids = await t1Resp.Content.ReadFromJsonAsync<TeacherDto>();
        Assert.NotNull(senseiKids);

        var t2Resp = await adminClient.PostAsJsonAsync(
            "/api/teachers",
            new CreateTeacherRequest("Sensei Adulto", "senseiadulto@profiles.test", null, null, "Teacher!123", []));
        var senseiAdult = await t2Resp.Content.ReadFromJsonAsync<TeacherDto>();
        Assert.NotNull(senseiAdult);

        var guardian = new GuardianInput(
            FullName: "Fernanda Responsavel",
            Rg: "98.765.432-1",
            Cpf: "505.606.707-80",
            Email: "fernanda@profiles.test",
            PhoneWhatsapp: "+5521977776666",
            Password: "FamilyPassword!123");

        var child1Req = new EnrollStudentRequest(
            FullName: "Joao Filho",
            Cpf: null,
            BirthDate: DateOnly.FromDateTime(DateTime.UtcNow.AddYears(-8)),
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
            TeacherIds: [senseiKids.Id],
            Guardian: guardian,
            Parq: new ParqInput(false, false, false, false, false, false, false, false),
            LegacyPaperSigned: false,
            WaiverAccepted: true,
            WaiverStudentSignatureBase64: null,
            WaiverGuardianSignatureBase64: null,
            LgpdConsentAccepted: true,
            LgpdConsentVersion: "v1.0");

        var child2Req = child1Req with
        {
            FullName = "Sofia Filha",
            BirthDate = DateOnly.FromDateTime(DateTime.UtcNow.AddYears(-14)),
            Sex = Sex.F
        };

        var selfReq = BuildAdultEnrollRequest(
            fullName: "Fernanda Responsavel",
            cpf: "505.606.707-80",
            email: "fernanda@profiles.test",
            password: "FamilyPassword!123",
            teacherIds: [senseiAdult.Id]) with
        {
            Sex = Sex.F,
            BirthDate = DateOnly.FromDateTime(DateTime.UtcNow.AddYears(-34))
        };

        Assert.Equal(HttpStatusCode.Created, (await adminClient.PostAsJsonAsync("/api/students", child1Req)).StatusCode);
        Assert.Equal(HttpStatusCode.Created, (await adminClient.PostAsJsonAsync("/api/students", child2Req)).StatusCode);
        Assert.Equal(HttpStatusCode.Created, (await adminClient.PostAsJsonAsync("/api/students", selfReq)).StatusCode);

        using var guardianClient = await CreateAuthenticatedClientAsync(slug, "fernanda@profiles.test", "FamilyPassword!123");

        var profilesResp = await guardianClient.GetAsync("/api/me/profiles");
        Assert.Equal(HttpStatusCode.OK, profilesResp.StatusCode);

        var profiles = await profilesResp.Content.ReadFromJsonAsync<List<StudentDetailDto>>();
        Assert.NotNull(profiles);
        Assert.Equal(3, profiles.Count);

        var joao = Assert.Single(profiles, p => p.FullName == "Joao Filho");
        Assert.Equal("avatar-kids-m", joao.ResolvedAvatarUrl);
        Assert.NotNull(joao.Teachers);
        Assert.Contains(joao.Teachers, t => t.Id == senseiKids.Id && t.FullName == "Sensei Kids");

        var sofia = Assert.Single(profiles, p => p.FullName == "Sofia Filha");
        Assert.Equal("avatar-juvenil-f", sofia.ResolvedAvatarUrl);
        Assert.NotNull(sofia.Teachers);
        Assert.Contains(sofia.Teachers, t => t.Id == senseiKids.Id && t.FullName == "Sensei Kids");

        var fernanda = Assert.Single(profiles, p => p.FullName == "Fernanda Responsavel");
        Assert.Equal("avatar-adult-f", fernanda.ResolvedAvatarUrl);
        Assert.NotNull(fernanda.Teachers);
        Assert.Contains(fernanda.Teachers, t => t.Id == senseiAdult.Id && t.FullName == "Sensei Adulto");
    }

    [Fact]
    public async Task ComorbidityCrud_AndMedicalCertificateGuards_EnforceValidationAndCleanup()
    {
        const string slug = "dojo-comorb-guards";
        await SeedAcademyWithAdminAsync(slug, "admin@guards.test", "AdminPassword!123");

        using var adminClient = await CreateAuthenticatedClientAsync(slug, "admin@guards.test", "AdminPassword!123");

        var teacherResp = await adminClient.PostAsJsonAsync(
            "/api/teachers",
            new CreateTeacherRequest("Prof Guard", "prof@guards.test", null, null, "Teacher!123", []));
        var teacher = await teacherResp.Content.ReadFromJsonAsync<TeacherDto>();
        Assert.NotNull(teacher);

        var studentResp = await adminClient.PostAsJsonAsync(
            "/api/students",
            BuildAdultEnrollRequest(
                fullName: "Aluno Guard",
                cpf: "606.707.808-90",
                email: "aluno@guards.test",
                password: "Student!123",
                teacherIds: [teacher.Id]));
        var student = await studentResp.Content.ReadFromJsonAsync<StudentDetailDto>();
        Assert.NotNull(student);

        using var teacherClient = await CreateAuthenticatedClientAsync(slug, "prof@guards.test", "Teacher!123");

        // Create, Update, Delete comorbidity
        var createResp = await teacherClient.PostAsJsonAsync(
            $"/api/students/{student.Id}/comorbidities",
            new CreateComorbidityRequest("Hipertensão", "Monitorar pressão", "Attention"));
        Assert.Equal(HttpStatusCode.Created, createResp.StatusCode);
        var created = await createResp.Content.ReadFromJsonAsync<ComorbidityFlagDto>();
        Assert.NotNull(created);

        var updateResp = await teacherClient.PutAsJsonAsync(
            $"/api/students/{student.Id}/comorbidities/{created.Id}",
            new UpdateComorbidityRequest("Hipertensão controlada", "Liberado com acompanhamento", "Info", false));
        Assert.Equal(HttpStatusCode.OK, updateResp.StatusCode);
        var updated = await updateResp.Content.ReadFromJsonAsync<ComorbidityFlagDto>();
        Assert.NotNull(updated);
        Assert.Equal("Info", updated.Severity);
        Assert.False(updated.IsActive);

        var deleteResp = await teacherClient.DeleteAsync($"/api/students/{student.Id}/comorbidities/{created.Id}");
        Assert.Equal(HttpStatusCode.NoContent, deleteResp.StatusCode);

        // Invalid base64 certificate -> 400 INVALID_MEDICAL_CERTIFICATE
        var invalidCertResp = await adminClient.PostAsJsonAsync(
            $"/api/students/{student.Id}/medical-certificate",
            new UploadMedicalCertificateRequest("not-valid-base64!!!", "application/pdf"));
        Assert.Equal(HttpStatusCode.BadRequest, invalidCertResp.StatusCode);
        var invalidCertErr = await invalidCertResp.Content.ReadFromJsonAsync<ApiError>();
        Assert.NotNull(invalidCertErr);
        Assert.Equal("INVALID_MEDICAL_CERTIFICATE", invalidCertErr.ErrorCode);

        // Oversized (> 5 MB) certificate -> 400 INVALID_MEDICAL_CERTIFICATE
        var oversizedBase64 = Convert.ToBase64String(new byte[StudentEndpoints.MaxMedicalCertificateBytes + 1]);
        var oversizedResp = await adminClient.PostAsJsonAsync(
            $"/api/students/{student.Id}/medical-certificate",
            new UploadMedicalCertificateRequest(oversizedBase64, "application/pdf"));
        Assert.Equal(HttpStatusCode.BadRequest, oversizedResp.StatusCode);
        var oversizedErr = await oversizedResp.Content.ReadFromJsonAsync<ApiError>();
        Assert.NotNull(oversizedErr);
        Assert.Equal("INVALID_MEDICAL_CERTIFICATE", oversizedErr.ErrorCode);

        // Upload valid cert, then replace it and verify old file is deleted from storage
        var firstUpload = await adminClient.PostAsJsonAsync(
            $"/api/students/{student.Id}/medical-certificate",
            new UploadMedicalCertificateRequest(SamplePdfBase64, "application/pdf"));
        Assert.Equal(HttpStatusCode.OK, firstUpload.StatusCode);
        var firstDto = await firstUpload.Content.ReadFromJsonAsync<StudentDetailDto>();
        Assert.NotNull(firstDto?.MedicalCertificateUrl);

        var secondUpload = await adminClient.PostAsJsonAsync(
            $"/api/students/{student.Id}/medical-certificate",
            new UploadMedicalCertificateRequest(SamplePdfBase64, "application/pdf"));
        Assert.Equal(HttpStatusCode.OK, secondUpload.StatusCode);
        var secondDto = await secondUpload.Content.ReadFromJsonAsync<StudentDetailDto>();
        Assert.NotNull(secondDto?.MedicalCertificateUrl);
        Assert.NotEqual(firstDto.MedicalCertificateUrl, secondDto.MedicalCertificateUrl);

        using (var scope = _factory.Services.CreateScope())
        {
            var storage = scope.ServiceProvider.GetRequiredService<IFileStorage>();
            Assert.Null(await storage.ReadBytesAsync(firstDto.MedicalCertificateUrl));
            Assert.NotNull(await storage.ReadBytesAsync(secondDto.MedicalCertificateUrl));
        }

        // Invalid review status -> 400 INVALID_REVIEW_STATUS
        var badReviewResp = await adminClient.PatchAsJsonAsync(
            $"/api/students/{student.Id}/medical-certificate/review",
            new MedicalCertificateReviewRequest("Maybe", null));
        Assert.Equal(HttpStatusCode.BadRequest, badReviewResp.StatusCode);
        var badReviewErr = await badReviewResp.Content.ReadFromJsonAsync<ApiError>();
        Assert.NotNull(badReviewErr);
        Assert.Equal("INVALID_REVIEW_STATUS", badReviewErr.ErrorCode);
    }
}
