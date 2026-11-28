using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using DojoMaster.Domain.Entities;
using DojoMaster.Domain.Enums;
using DojoMaster.Infrastructure.Pdf;
using DojoMaster.Infrastructure.Persistence;
using DojoMaster.Services.Abstractions;
using DojoMaster.Services.Common;
using DojoMaster.Services.DTOs;
using DojoMaster.Tests.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using QuestPDF.Infrastructure;
using UglyToad.PdfPig;
using Xunit;

namespace DojoMaster.Tests.Pdf;

public sealed class EnrollmentPdfTests : IClassFixture<ApiTestFactory>
{
    private readonly ApiTestFactory _factory;

    // 1x1 transparent PNG
    private const string SamplePngBase64 =
        "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mNkYAAAAAYAAjCB0C8AAAAASUVORK5CYII=";

    public EnrollmentPdfTests(ApiTestFactory factory)
    {
        QuestPDF.Settings.License = LicenseType.Community;
        _factory = factory;
    }

    private async Task<(Academy Academy, User Admin)> SeedAcademyWithAdminAsync(
        string slug,
        string name,
        string adminEmail,
        string password)
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        var academy = new Academy
        {
            Id = Guid.NewGuid(),
            Name = name,
            Slug = slug,
            AddressDisplay = "Alameda São Boa Ventura, 19 - Fonseca, Niterói/RJ",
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
    public void GeneratePdf_ProducesValid4PagePdf_ContainingStudentNameModalitiesParqAndLei6765Text()
    {
        IEnrollmentPdfGenerator generator = new QuestPdfEnrollmentPdfGenerator();
        var signatureBytes = Convert.FromBase64String(SamplePngBase64);

        var model = new EnrollmentPdfModel(
            Academy: new AcademyPdfBranding(
                AcademyName: "CT Michael Queixo JJ",
                AddressDisplay: "Alameda São Boa Ventura, 19 - Fonseca, Niterói/RJ",
                PrimaryColor: "#B91C1C",
                SecondaryColor: "#1E293B"),
            Student: new StudentPdfInfo(
                FullName: "Pedro Henrique Silva",
                Cpf: "123.456.789-00",
                BirthDate: new DateOnly(2014, 7, 20),
                Sex: Sex.M,
                AddressDisplay: "Rua das Flores, 100 - Niterói/RJ",
                Email: "pedro@example.test",
                Phone: "(21) 99999-1111",
                EnrollmentDate: new DateOnly(2026, 11, 27),
                SelectedModalities: ["Jiu-Jitsu", "Judô"],
                OtherModalityName: "Luta Livre",
                PlanType: PlanType.Anual,
                PaymentMethod: PaymentMethodPreference.BoletoBolix,
                IsMinor: true),
            Guardian: new GuardianPdfInfo(
                FullName: "Carlos Alberto Silva",
                Rg: "12.345.678-9",
                Cpf: "987.654.321-00"),
            Parq: new ParqPdfInfo(
                Q1HeartBp: false,
                Q2ChestPain: false,
                Q3Dizziness: true,
                Q4BoneJoint: false,
                Q5ContinuousMedication: false,
                Q6HeartBpTreatment: false,
                Q7SurgeryOrTreatment: true,
                Q8OtherReason: false,
                Location: "Niterói/RJ",
                SignedAtUtc: new DateTime(2026, 11, 27, 15, 30, 0, DateTimeKind.Utc)),
            StudentSignatureBytes: signatureBytes,
            GuardianSignatureBytes: signatureBytes);

        var pdfBytes = generator.Generate(model);

        Assert.NotNull(pdfBytes);
        Assert.True(pdfBytes.Length > 1000, "Generated PDF should be non-trivial in size.");
        Assert.Equal("%PDF-", Encoding.ASCII.GetString(pdfBytes, 0, 5));

        using var document = PdfDocument.Open(pdfBytes);
        Assert.Equal(4, document.NumberOfPages);

        var page1 = document.GetPage(1).Text;
        var page2 = document.GetPage(2).Text;
        var page3 = document.GetPage(3).Text;
        var page4 = document.GetPage(4).Text;

        // Page 1 assertions: branding, student data, modalities, plan, minor declaration, footer
        Assert.Contains("CT Michael Queixo JJ", page1);
        Assert.Contains("FICHA DE CADASTRO", page1);
        Assert.Contains("Pedro Henrique Silva", page1);
        Assert.Contains("[X] Jiu-Jitsu", page1);
        Assert.Contains("[X] Judô", page1);
        Assert.Contains("[ ] Muay Thai", page1);
        Assert.Contains("Luta Livre", page1);
        Assert.Contains("[X] Anual", page1);
        Assert.Contains("DECLARAÇÃO PARA MENORES DE IDADE", page1);
        Assert.Contains("Carlos Alberto Silva", page1);
        Assert.Contains("12.345.678-9", page1);
        Assert.Contains("plena condição física e mental para prática de esportes", page1);
        Assert.Contains("Alameda São Boa Ventura, 19", page1);

        // Page 2 assertions: PAR-Q questions 1-5
        Assert.Contains("QUESTIONÁRIO DE PRONTIDÃO PARA ATIVIDADE FÍSICA", page2);
        Assert.Contains("1.", page2);
        Assert.Contains("5.", page2);
        Assert.Contains("[X] SIM", page2); // Q3 = true

        // Page 3 assertions: PAR-Q questions 6-8 + location + date
        Assert.Contains("QUESTIONÁRIO DE PRONTIDÃO PARA ATIVIDADE FÍSICA", page3);
        Assert.Contains("6.", page3);
        Assert.Contains("8.", page3);
        Assert.Contains("[X] SIM", page3); // Q7 = true
        Assert.Contains("Niterói/RJ", page3);

        // Page 4 assertions: Termo de Responsabilidade + Lei Estadual RJ nº 6765/2014
        Assert.Contains("TERMO DE RESPONSABILIDADE", page4);
        Assert.Contains("6765", page4);
        Assert.Contains("05 DE MAIO DE 2014", page4);
        Assert.Contains("Art. 1º", page4);
        Assert.Contains("Art. 2º", page4);
        Assert.Contains("Art. 3º", page4);
        Assert.Contains("Parágrafo único", page4);
    }

    [Fact]
    public void GeneratePdf_WhenParqIsNull_RendersUncheckedSimAndNaoBoxesOnPages2And3()
    {
        IEnrollmentPdfGenerator generator = new QuestPdfEnrollmentPdfGenerator();

        var model = new EnrollmentPdfModel(
            Academy: new AcademyPdfBranding(
                AcademyName: "CT Legacy Paper",
                AddressDisplay: "Rua Exemplo, 42 - Niterói/RJ",
                PrimaryColor: "#B91C1C",
                SecondaryColor: "#1E293B"),
            Student: new StudentPdfInfo(
                FullName: "Aluno Ficha Papel",
                Cpf: "555.666.777-88",
                BirthDate: new DateOnly(1990, 6, 15),
                Sex: Sex.M,
                AddressDisplay: null,
                Email: "legado@example.test",
                Phone: null,
                EnrollmentDate: new DateOnly(2026, 11, 27),
                SelectedModalities: ["Jiu-Jitsu"],
                OtherModalityName: null,
                PlanType: PlanType.Mensal,
                PaymentMethod: PaymentMethodPreference.Cash,
                IsMinor: false),
            Guardian: null,
            Parq: null);

        var pdfBytes = generator.Generate(model);

        using var document = PdfDocument.Open(pdfBytes);
        Assert.Equal(4, document.NumberOfPages);

        var page2 = document.GetPage(2).Text;
        var page3 = document.GetPage(3).Text;

        Assert.DoesNotContain("[X] SIM", page2);
        Assert.DoesNotContain("[X] NÃO", page2);
        Assert.Contains("[ ] SIM", page2);
        Assert.Contains("[ ] NÃO", page2);

        Assert.DoesNotContain("[X] SIM", page3);
        Assert.DoesNotContain("[X] NÃO", page3);
        Assert.Contains("[ ] SIM", page3);
        Assert.Contains("[ ] NÃO", page3);
    }

    [Fact]
    public async Task GetEnrollmentPdfEndpoint_AsStudentOwner_ReturnsApplicationPdf()
    {
        await SeedAcademyWithAdminAsync(
            slug: "dojo-pdf-owner",
            name: "CT Owner PDF",
            adminEmail: "admin@pdfowner.test",
            password: "AdminPassword!123");

        using var publicClient = _factory.CreateClient();
        var enrollRequest = new EnrollStudentRequest(
            FullName: "Aluno Dono PDF",
            Cpf: "111.222.333-44",
            BirthDate: new DateOnly(1994, 3, 15),
            Sex: Sex.M,
            AvatarUrl: null,
            AddressJson: "{\"street\":\"Rua A, 10\",\"city\":\"Niterói\"}",
            Email: "dono@pdfowner.test",
            Phone: "+5521999992222",
            Password: "OwnerPassword!123",
            EnrollmentDate: new DateOnly(2026, 11, 27),
            PlanType: PlanType.Mensal,
            PaymentMethod: PaymentMethodPreference.Pix,
            ModalityIds: null,
            OtherModalityName: null,
            TeacherIds: null,
            Guardian: null,
            Parq: new ParqInput(false, false, false, false, false, false, false, false, "Niterói/RJ"),
            LegacyPaperSigned: false,
            WaiverAccepted: true,
            WaiverStudentSignatureBase64: $"data:image/png;base64,{SamplePngBase64}",
            WaiverGuardianSignatureBase64: null,
            LgpdConsentAccepted: true,
            LgpdConsentVersion: "v1.0");

        var enrollResp = await publicClient.PostAsJsonAsync(
            "/api/public/academies/dojo-pdf-owner/enroll",
            enrollRequest);
        Assert.Equal(HttpStatusCode.Created, enrollResp.StatusCode);
        var student = await enrollResp.Content.ReadFromJsonAsync<StudentDetailDto>();
        Assert.NotNull(student);

        using var ownerClient = await CreateAuthenticatedClientAsync(
            "dojo-pdf-owner",
            "dono@pdfowner.test",
            "OwnerPassword!123");

        var pdfResp = await ownerClient.GetAsync($"/api/students/{student.Id}/enrollment-pdf");
        Assert.Equal(HttpStatusCode.OK, pdfResp.StatusCode);
        Assert.Equal("application/pdf", pdfResp.Content.Headers.ContentType?.MediaType);

        var bytes = await pdfResp.Content.ReadAsByteArrayAsync();
        Assert.True(bytes.Length > 1000);
        Assert.Equal("%PDF-", Encoding.ASCII.GetString(bytes, 0, 5));

        using var doc = PdfDocument.Open(bytes);
        Assert.Equal(4, doc.NumberOfPages);
        Assert.Contains("Aluno Dono PDF", doc.GetPage(1).Text);
        Assert.Contains("CT Owner PDF", doc.GetPage(1).Text);
    }

    [Fact]
    public async Task GetEnrollmentPdfEndpoint_AsOtherStudent_Returns403Forbidden()
    {
        await SeedAcademyWithAdminAsync(
            slug: "dojo-pdf-other",
            name: "CT Other Student PDF",
            adminEmail: "admin@pdfother.test",
            password: "AdminPassword!123");

        using var publicClient = _factory.CreateClient();

        var student1Resp = await publicClient.PostAsJsonAsync(
            "/api/public/academies/dojo-pdf-other/enroll",
            new EnrollStudentRequest(
                FullName: "Aluno Um PDF",
                Cpf: "222.333.444-55",
                BirthDate: new DateOnly(1992, 4, 10),
                Sex: Sex.F,
                AvatarUrl: null,
                AddressJson: null,
                Email: "aluno1@pdfother.test",
                Phone: null,
                Password: "Password1!123",
                EnrollmentDate: null,
                PlanType: PlanType.Trimestral,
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
        Assert.Equal(HttpStatusCode.Created, student1Resp.StatusCode);
        var student1 = await student1Resp.Content.ReadFromJsonAsync<StudentDetailDto>();
        Assert.NotNull(student1);

        var student2Resp = await publicClient.PostAsJsonAsync(
            "/api/public/academies/dojo-pdf-other/enroll",
            new EnrollStudentRequest(
                FullName: "Aluno Dois PDF",
                Cpf: "333.444.555-66",
                BirthDate: new DateOnly(1993, 8, 22),
                Sex: Sex.M,
                AvatarUrl: null,
                AddressJson: null,
                Email: "aluno2@pdfother.test",
                Phone: null,
                Password: "Password2!123",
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
        Assert.Equal(HttpStatusCode.Created, student2Resp.StatusCode);

        using var otherStudentClient = await CreateAuthenticatedClientAsync(
            "dojo-pdf-other",
            "aluno2@pdfother.test",
            "Password2!123");

        var pdfResp = await otherStudentClient.GetAsync($"/api/students/{student1.Id}/enrollment-pdf");
        Assert.Equal(HttpStatusCode.Forbidden, pdfResp.StatusCode);

        var err = await pdfResp.Content.ReadFromJsonAsync<ApiError>();
        Assert.NotNull(err);
        Assert.Equal("FORBIDDEN", err.ErrorCode);
    }

    [Fact]
    public async Task GetEnrollmentPdfEndpoint_AsUnassignedTeacher_Returns403Forbidden()
    {
        await SeedAcademyWithAdminAsync(
            slug: "dojo-pdf-teacher",
            name: "CT Teacher PDF",
            adminEmail: "admin@pdfteacher.test",
            password: "AdminPassword!123");

        using var adminClient = await CreateAuthenticatedClientAsync(
            "dojo-pdf-teacher",
            "admin@pdfteacher.test",
            "AdminPassword!123");

        var teacherResp = await adminClient.PostAsJsonAsync(
            "/api/teachers",
            new CreateTeacherRequest(
                "Prof Nao Vinculado",
                "prof.unassigned@pdfteacher.test",
                null,
                null,
                "TeacherPass!123",
                []));
        Assert.Equal(HttpStatusCode.Created, teacherResp.StatusCode);

        var studentResp = await adminClient.PostAsJsonAsync(
            "/api/students",
            new EnrollStudentRequest(
                FullName: "Aluno Sem Professor",
                Cpf: "444.555.666-77",
                BirthDate: new DateOnly(1990, 1, 1),
                Sex: Sex.M,
                AvatarUrl: null,
                AddressJson: null,
                Email: "aluno@pdfteacher.test",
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
        Assert.Equal(HttpStatusCode.Created, studentResp.StatusCode);
        var student = await studentResp.Content.ReadFromJsonAsync<StudentDetailDto>();
        Assert.NotNull(student);

        using var teacherClient = await CreateAuthenticatedClientAsync(
            "dojo-pdf-teacher",
            "prof.unassigned@pdfteacher.test",
            "TeacherPass!123");

        var pdfResp = await teacherClient.GetAsync($"/api/students/{student.Id}/enrollment-pdf");
        Assert.Equal(HttpStatusCode.Forbidden, pdfResp.StatusCode);

        var err = await pdfResp.Content.ReadFromJsonAsync<ApiError>();
        Assert.NotNull(err);
        Assert.Equal("FORBIDDEN", err.ErrorCode);
    }

    [Fact]
    public async Task GetEnrollmentPdfEndpoint_ForMinor_PrintsGuardianFullNameNotEmail()
    {
        await SeedAcademyWithAdminAsync(
            slug: "dojo-pdf-minor-guardian",
            name: "CT Minor Guardian PDF",
            adminEmail: "admin@pdfminor.test",
            password: "AdminPassword!123");

        using var publicClient = _factory.CreateClient();
        var enrollResp = await publicClient.PostAsJsonAsync(
            "/api/public/academies/dojo-pdf-minor-guardian/enroll",
            new EnrollStudentRequest(
                FullName: "Gabriel Menor PDF",
                Cpf: null,
                BirthDate: new DateOnly(2016, 4, 15),
                Sex: Sex.M,
                AvatarUrl: null,
                AddressJson: null,
                Email: null,
                Phone: null,
                Password: null,
                EnrollmentDate: new DateOnly(2026, 11, 27),
                PlanType: PlanType.Mensal,
                PaymentMethod: PaymentMethodPreference.Pix,
                ModalityIds: null,
                OtherModalityName: null,
                TeacherIds: null,
                Guardian: new GuardianInput(
                    FullName: "Fernanda Souza Responsavel",
                    Rg: "22.333.444-5",
                    Cpf: "555.444.333-22",
                    Email: "fernanda.resp@pdfminor.test",
                    PhoneWhatsapp: "(21) 98888-3333",
                    Password: "GuardianPassword!123"),
                Parq: new ParqInput(false, false, false, false, false, false, false, false, "Niterói/RJ"),
                LegacyPaperSigned: false,
                WaiverAccepted: true,
                WaiverStudentSignatureBase64: null,
                WaiverGuardianSignatureBase64: $"data:image/png;base64,{SamplePngBase64}",
                LgpdConsentAccepted: true,
                LgpdConsentVersion: "v1.0"));
        Assert.Equal(HttpStatusCode.Created, enrollResp.StatusCode);
        var minor = await enrollResp.Content.ReadFromJsonAsync<StudentDetailDto>();
        Assert.NotNull(minor);

        using var guardianClient = await CreateAuthenticatedClientAsync(
            "dojo-pdf-minor-guardian",
            "fernanda.resp@pdfminor.test",
            "GuardianPassword!123");

        var pdfResp = await guardianClient.GetAsync($"/api/students/{minor.Id}/enrollment-pdf");
        Assert.Equal(HttpStatusCode.OK, pdfResp.StatusCode);

        var bytes = await pdfResp.Content.ReadAsByteArrayAsync();
        using var doc = PdfDocument.Open(bytes);
        var page1 = doc.GetPage(1).Text;

        Assert.Contains("Fernanda Souza Responsavel", page1);
        Assert.DoesNotContain("fernanda.resp@pdfminor.test", page1);
    }
}
