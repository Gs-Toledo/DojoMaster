using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using DojoMaster.Domain.Entities;
using DojoMaster.Domain.Enums;
using DojoMaster.Infrastructure.Excel;
using DojoMaster.Infrastructure.Persistence;
using DojoMaster.Services.Abstractions;
using DojoMaster.Services.Common;
using DojoMaster.Services.DTOs;
using DojoMaster.Tests.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace DojoMaster.Tests.Onboarding;

public sealed class ExcelImportAndFirstLoginTests : IClassFixture<ApiTestFactory>
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() }
    };

    private readonly ApiTestFactory _factory;

    public ExcelImportAndFirstLoginTests(ApiTestFactory factory)
    {
        _factory = factory;
    }

    private async Task<(Academy Academy, string AdminToken)> SeedAdminWithModalityAndPlanAsync(string slug)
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
            FullName = "Admin Import",
            Email = $"admin@{slug}.test",
            PasswordHash = BCrypt.Net.BCrypt.HashPassword("AdminPass123"),
            Role = UserRole.Admin,
            IsActive = true
        };

        var modality = new Modality
        {
            Id = Guid.NewGuid(),
            AcademyId = academy.Id,
            Name = "Jiu-Jitsu",
            IsActive = true
        };

        var plan = new Plan
        {
            Id = Guid.NewGuid(),
            AcademyId = academy.Id,
            Name = "Plano Mensal",
            PlanType = PlanType.Mensal,
            AmountCents = 18000,
            IsActive = true
        };

        db.Academies.Add(academy);
        db.Users.Add(admin);
        db.Modalities.Add(modality);
        db.Plans.Add(plan);
        await db.SaveChangesAsync();

        using var client = _factory.CreateClient();
        var loginResp = await client.PostAsJsonAsync(
            "/api/auth/login",
            new LoginRequest(slug, admin.Email, "AdminPass123"));
        var tokens = await loginResp.Content.ReadFromJsonAsync<AuthTokenResponse>(JsonOptions);
        return (academy, tokens!.AccessToken);
    }

    [Fact]
    public async Task DownloadImportTemplate_ReturnsValidXlsxWithExpectedHeaders()
    {
        var (_, token) = await SeedAdminWithModalityAndPlanAsync("dojo-xlsx-tpl");
        using var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        var resp = await client.GetAsync("/api/students/import-template");
        Assert.Equal(HttpStatusCode.OK, resp.StatusCode);
        Assert.Equal(
            "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
            resp.Content.Headers.ContentType!.MediaType);

        var bytes = await resp.Content.ReadAsByteArrayAsync();
        Assert.True(bytes.Length > 200);

        var workbook = new MinimalXlsxWorkbookService();
        using var ms = new MemoryStream(bytes);
        var rows = workbook.ReadFirstSheetRows(ms);
        Assert.True(rows.Count >= 2);
        Assert.Equal("NomeCompleto", rows[0][0]);
        Assert.Equal("BolsistaOuIsento", rows[0][10]);
    }

    [Fact]
    public async Task ImportStudents_DryRunAndExecute_HandlesDuplicatesMinorValidationAndForcedFirstPasswordChange()
    {
        var (academy, token) = await SeedAdminWithModalityAndPlanAsync("dojo-xlsx-import");
        using var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        var workbook = new MinimalXlsxWorkbookService();
        var xlsxBytes = workbook.BuildWorkbook(
        [
            new ExcelSheetData("Alunos",
            [
                ["NomeCompleto", "CPF", "DataNascimento", "Sexo", "Email", "WhatsApp", "Modalidades", "Plano", "FormaPagamento", "DiaVencimento", "BolsistaOuIsento", "ResponsavelNome", "ResponsavelCPF", "ResponsavelEmail", "ResponsavelWhatsApp"],
                // Valid adult
                ["João Importado", "11122233344", "15/05/1995", "M", "joao.imp@dojo.test", "11999991111", "Jiu-Jitsu", "Plano Mensal", "Pix", "10", "Nao", "", "", "", ""],
                // Duplicate CPF in same file
                ["João Clone", "11122233344", "10/01/1990", "M", "clone@dojo.test", "11999992222", "Jiu-Jitsu", "", "Pix", "10", "Sim", "", "", "", ""],
                // Invalid minor without guardian
                ["Pedro Menor", "", "01/01/2018", "M", "", "", "Jiu-Jitsu", "", "Pix", "10", "Nao", "", "", "", ""],
                // Valid exempt adult
                ["Maria Bolsista", "55566677788", "20/08/1992", "F", "maria.bolsa@dojo.test", "11999993333", "Jiu-Jitsu", "Plano Mensal", "Pix", "10", "Sim", "", "", "", ""]
            ])
        ]);

        // 1. Dry-run: nothing saved
        using (var form = new MultipartFormDataContent())
        {
            var fileContent = new ByteArrayContent(xlsxBytes);
            fileContent.Headers.ContentType = new MediaTypeHeaderValue("application/vnd.openxmlformats-officedocument.spreadsheetml.sheet");
            form.Add(fileContent, "file", "alunos.xlsx");

            var dryResp = await client.PostAsync("/api/students/import?dryRun=true", form);
            Assert.Equal(HttpStatusCode.OK, dryResp.StatusCode);
            var dryResult = await dryResp.Content.ReadFromJsonAsync<StudentImportResultDto>(JsonOptions);
            Assert.NotNull(dryResult);
            Assert.True(dryResult!.DryRun);
            Assert.Equal(4, dryResult.TotalRows);
            Assert.Equal(2, dryResult.ValidCount);
            Assert.Equal(1, dryResult.SkippedDuplicateCount);
            Assert.Equal(1, dryResult.ErrorCount);
            Assert.Equal(0, dryResult.ImportedCount);
        }

        // 2. Execute import
        StudentImportResultDto? execResult;
        using (var form = new MultipartFormDataContent())
        {
            var fileContent = new ByteArrayContent(xlsxBytes);
            fileContent.Headers.ContentType = new MediaTypeHeaderValue("application/vnd.openxmlformats-officedocument.spreadsheetml.sheet");
            form.Add(fileContent, "file", "alunos.xlsx");

            var execResp = await client.PostAsync("/api/students/import?dryRun=false", form);
            Assert.Equal(HttpStatusCode.OK, execResp.StatusCode);
            execResult = await execResp.Content.ReadFromJsonAsync<StudentImportResultDto>(JsonOptions);
            Assert.NotNull(execResult);
            Assert.Equal(2, execResult!.ImportedCount);
        }

        var joaoRow = execResult!.Rows.First(r => r.Email == "joao.imp@dojo.test");
        Assert.False(string.IsNullOrWhiteSpace(joaoRow.TemporaryPassword));

        // 3. Idempotency: re-uploading same file marks João and Maria as Duplicate
        using (var form = new MultipartFormDataContent())
        {
            var fileContent = new ByteArrayContent(xlsxBytes);
            form.Add(fileContent, "file", "alunos.xlsx");

            var secondResp = await client.PostAsync("/api/students/import?dryRun=false", form);
            var secondResult = await secondResp.Content.ReadFromJsonAsync<StudentImportResultDto>(JsonOptions);
            Assert.Equal(0, secondResult!.ImportedCount);
            Assert.Equal(3, secondResult.SkippedDuplicateCount);
        }

        // 4. First login with temporary password: /api/auth/me returns mustChangePassword=true,
        //    business endpoints are blocked with 403 PASSWORD_CHANGE_REQUIRED!
        using var studentClient = _factory.CreateClient();
        var loginResp = await studentClient.PostAsJsonAsync(
            "/api/auth/login",
            new LoginRequest(academy.Slug, "joao.imp@dojo.test", joaoRow.TemporaryPassword!));
        Assert.Equal(HttpStatusCode.OK, loginResp.StatusCode);
        var initialTokens = await loginResp.Content.ReadFromJsonAsync<AuthTokenResponse>(JsonOptions);

        studentClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", initialTokens!.AccessToken);

        var meResp = await studentClient.GetAsync("/api/auth/me");
        Assert.Equal(HttpStatusCode.OK, meResp.StatusCode);
        var me = await meResp.Content.ReadFromJsonAsync<CurrentUserDto>(JsonOptions);
        Assert.True(me!.MustChangePassword);

        // Business endpoint MUST be blocked with 403 PASSWORD_CHANGE_REQUIRED
        var blockedProfiles = await studentClient.GetAsync("/api/me/profiles");
        Assert.Equal(HttpStatusCode.Forbidden, blockedProfiles.StatusCode);
        var blockedErr = await blockedProfiles.Content.ReadFromJsonAsync<ApiError>(JsonOptions);
        Assert.Equal("PASSWORD_CHANGE_REQUIRED", blockedErr!.ErrorCode);

        // Reusing temporary password MUST be rejected
        var reuseResp = await studentClient.PostAsJsonAsync(
            "/api/auth/change-initial-password",
            new ChangeInitialPasswordRequest(joaoRow.TemporaryPassword!, joaoRow.TemporaryPassword!));
        Assert.Equal(HttpStatusCode.BadRequest, reuseResp.StatusCode);
        var reuseErr = await reuseResp.Content.ReadFromJsonAsync<ApiError>(JsonOptions);
        Assert.Equal("PASSWORD_REUSE_NOT_ALLOWED", reuseErr!.ErrorCode);

        // Changing to a valid new password succeeds, revokes old refresh token, and unblocks /api/me/profiles!
        var changeResp = await studentClient.PostAsJsonAsync(
            "/api/auth/change-initial-password",
            new ChangeInitialPasswordRequest(joaoRow.TemporaryPassword!, "NovaSenha2026"));
        Assert.Equal(HttpStatusCode.OK, changeResp.StatusCode);
        var newTokens = await changeResp.Content.ReadFromJsonAsync<AuthTokenResponse>(JsonOptions);
        Assert.NotNull(newTokens);

        // Old refresh token must be revoked
        var oldRefreshResp = await studentClient.PostAsJsonAsync(
            "/api/auth/refresh",
            new RefreshRequest(initialTokens.RefreshToken));
        Assert.Equal(HttpStatusCode.Unauthorized, oldRefreshResp.StatusCode);

        // New token unlocks /api/me/profiles and /api/auth/me shows mustChangePassword=false
        studentClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", newTokens!.AccessToken);
        var unlockedProfiles = await studentClient.GetAsync("/api/me/profiles");
        Assert.Equal(HttpStatusCode.OK, unlockedProfiles.StatusCode);

        var meAfter = await (await studentClient.GetAsync("/api/auth/me")).Content.ReadFromJsonAsync<CurrentUserDto>(JsonOptions);
        Assert.False(meAfter!.MustChangePassword);
    }

    [Fact]
    public async Task ImportStudents_CorruptedFile_ReturnsBadRequest()
    {
        var (_, token) = await SeedAdminWithModalityAndPlanAsync("dojo-xlsx-bad");
        using var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        using var form = new MultipartFormDataContent();
        form.Add(new ByteArrayContent("not-a-zip-file"u8.ToArray()), "file", "corrupted.xlsx");

        var resp = await client.PostAsync("/api/students/import?dryRun=true", form);
        Assert.Equal(HttpStatusCode.BadRequest, resp.StatusCode);
        var err = await resp.Content.ReadFromJsonAsync<ApiError>(JsonOptions);
        Assert.Equal("INVALID_EXCEL_FILE", err!.ErrorCode);
    }
}
