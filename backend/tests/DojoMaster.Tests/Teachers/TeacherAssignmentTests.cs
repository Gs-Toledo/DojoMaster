using System.IdentityModel.Tokens.Jwt;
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

namespace DojoMaster.Tests.Teachers;

public sealed class TeacherAssignmentTests : IClassFixture<ApiTestFactory>
{
    private readonly ApiTestFactory _factory;

    public TeacherAssignmentTests(ApiTestFactory factory)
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
    public async Task GetModalities_SeedsOfficialElevenModalities_WhenEmpty()
    {
        await SeedAcademyWithAdminAsync(
            slug: "dojo-modalities-seed",
            adminEmail: "admin@modalities.test",
            password: "AdminPassword!123");

        using var client = await CreateAuthenticatedClientAsync(
            "dojo-modalities-seed",
            "admin@modalities.test",
            "AdminPassword!123");

        var response = await client.GetAsync("/api/modalities");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var modalities = await response.Content.ReadFromJsonAsync<List<ModalityDto>>();
        Assert.NotNull(modalities);
        Assert.Equal(11, modalities.Count);

        var expectedNames = new[]
        {
            "Jiu-Jitsu",
            "Muay Thai",
            "Capoeira",
            "Kickboxing",
            "Boxe",
            "Crossfight",
            "Judô",
            "Karatê",
            "Taekwondo",
            "Funcional",
            "Defesa Pessoal"
        };

        foreach (var expected in expectedNames)
        {
            Assert.Contains(modalities, m => m.Name == expected && m.IsActive);
        }
    }

    [Fact]
    public async Task CreateTeacher_AsAdmin_CreatesUserWithTeacherRoleAndLinksModalities()
    {
        await SeedAcademyWithAdminAsync(
            slug: "dojo-create-teacher",
            adminEmail: "admin@createteacher.test",
            password: "AdminPassword!123");

        using var client = await CreateAuthenticatedClientAsync(
            "dojo-create-teacher",
            "admin@createteacher.test",
            "AdminPassword!123");

        var modalitiesResponse = await client.GetAsync("/api/modalities");
        Assert.Equal(HttpStatusCode.OK, modalitiesResponse.StatusCode);
        var modalities = await modalitiesResponse.Content.ReadFromJsonAsync<List<ModalityDto>>();
        Assert.NotNull(modalities);

        var selectedModalities = modalities
            .Where(m => m.Name is "Jiu-Jitsu" or "Judô")
            .ToList();
        Assert.Equal(2, selectedModalities.Count);

        var createResponse = await client.PostAsJsonAsync(
            "/api/teachers",
            new CreateTeacherRequest(
                FullName: "Mestre Carlos Gracie",
                Email: "Carlos.Gracie@Dojo.Test",
                Cpf: "123.456.789-01",
                PhoneWhatsapp: "+5511999998888",
                Password: "TeacherPassword!123",
                ModalityIds: selectedModalities.Select(m => m.Id).ToList()));

        Assert.Equal(HttpStatusCode.Created, createResponse.StatusCode);

        var teacher = await createResponse.Content.ReadFromJsonAsync<TeacherDto>();
        Assert.NotNull(teacher);
        Assert.NotEqual(Guid.Empty, teacher.Id);
        Assert.NotEqual(Guid.Empty, teacher.UserId);
        Assert.Equal("Mestre Carlos Gracie", teacher.FullName);
        Assert.Equal("carlos.gracie@dojo.test", teacher.Email);
        Assert.Equal("+5511999998888", teacher.PhoneWhatsapp);
        Assert.True(teacher.IsActive);
        Assert.Equal(2, teacher.Modalities.Count);
        Assert.Contains(teacher.Modalities, m => m.Name == "Jiu-Jitsu");
        Assert.Contains(teacher.Modalities, m => m.Name == "Judô");

        using var teacherClient = _factory.CreateClient();
        var loginResponse = await teacherClient.PostAsJsonAsync(
            "/api/auth/login",
            new LoginRequest("dojo-create-teacher", "carlos.gracie@dojo.test", "TeacherPassword!123"));

        Assert.Equal(HttpStatusCode.OK, loginResponse.StatusCode);
        var tokens = await loginResponse.Content.ReadFromJsonAsync<AuthTokenResponse>();
        Assert.NotNull(tokens);

        var jwt = new JwtSecurityTokenHandler().ReadJwtToken(tokens.AccessToken);
        Assert.Equal("Teacher", jwt.Claims.FirstOrDefault(c => c.Type == "role")?.Value);
    }

    [Fact]
    public async Task GetTeachers_OnlyReturnsTeachersFromAuthenticatedAcademy()
    {
        var (academyA, _) = await SeedAcademyWithAdminAsync(
            slug: "dojo-tenant-a",
            adminEmail: "admin@tenanta.test",
            password: "AdminPassword!123");

        var (academyB, _) = await SeedAcademyWithAdminAsync(
            slug: "dojo-tenant-b",
            adminEmail: "admin@tenantb.test",
            password: "AdminPassword!123");

        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

            var userA = new User
            {
                Id = Guid.NewGuid(),
                AcademyId = academyA.Id,
                Email = "prof.a@tenanta.test",
                PasswordHash = BCrypt.Net.BCrypt.HashPassword("Pass!123"),
                Role = UserRole.Teacher,
                IsActive = true
            };
            var teacherA = new Teacher
            {
                Id = Guid.NewGuid(),
                AcademyId = academyA.Id,
                UserId = userA.Id,
                FullName = "Professor Academia A",
                IsActive = true
            };

            var userB = new User
            {
                Id = Guid.NewGuid(),
                AcademyId = academyB.Id,
                Email = "prof.b@tenantb.test",
                PasswordHash = BCrypt.Net.BCrypt.HashPassword("Pass!123"),
                Role = UserRole.Teacher,
                IsActive = true
            };
            var teacherB = new Teacher
            {
                Id = Guid.NewGuid(),
                AcademyId = academyB.Id,
                UserId = userB.Id,
                FullName = "Professor Academia B",
                IsActive = true
            };

            db.Users.AddRange(userA, userB);
            db.Teachers.AddRange(teacherA, teacherB);
            await db.SaveChangesAsync();
        }

        using var clientA = await CreateAuthenticatedClientAsync(
            "dojo-tenant-a",
            "admin@tenanta.test",
            "AdminPassword!123");

        var response = await clientA.GetAsync("/api/teachers");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var teachers = await response.Content.ReadFromJsonAsync<List<TeacherDto>>();
        Assert.NotNull(teachers);
        Assert.Single(teachers);
        Assert.Equal("Professor Academia A", teachers[0].FullName);
        Assert.DoesNotContain(teachers, t => t.FullName == "Professor Academia B");
    }

    [Fact]
    public async Task UpdateTeacher_AsAdmin_UpdatesModalitiesAndStatus()
    {
        await SeedAcademyWithAdminAsync(
            slug: "dojo-update-teacher",
            adminEmail: "admin@updateteacher.test",
            password: "AdminPassword!123");

        using var client = await CreateAuthenticatedClientAsync(
            "dojo-update-teacher",
            "admin@updateteacher.test",
            "AdminPassword!123");

        var modalitiesResponse = await client.GetAsync("/api/modalities");
        Assert.Equal(HttpStatusCode.OK, modalitiesResponse.StatusCode);
        var modalities = await modalitiesResponse.Content.ReadFromJsonAsync<List<ModalityDto>>();
        Assert.NotNull(modalities);

        var jiuJitsu = modalities.Single(m => m.Name == "Jiu-Jitsu");
        var muayThai = modalities.Single(m => m.Name == "Muay Thai");
        var boxe = modalities.Single(m => m.Name == "Boxe");

        var createResponse = await client.PostAsJsonAsync(
            "/api/teachers",
            new CreateTeacherRequest(
                FullName: "Sensei Inicial",
                Email: "sensei@updateteacher.test",
                Cpf: null,
                PhoneWhatsapp: "+5511900001111",
                Password: "TeacherPassword!123",
                ModalityIds: [jiuJitsu.Id]));

        Assert.Equal(HttpStatusCode.Created, createResponse.StatusCode);
        var created = await createResponse.Content.ReadFromJsonAsync<TeacherDto>();
        Assert.NotNull(created);

        var updateResponse = await client.PutAsJsonAsync(
            $"/api/teachers/{created.Id}",
            new UpdateTeacherRequest(
                FullName: "Sensei Atualizado",
                IsActive: false,
                PhoneWhatsapp: "+5511988887777",
                ModalityIds: [muayThai.Id, boxe.Id]));

        Assert.Equal(HttpStatusCode.OK, updateResponse.StatusCode);

        var updated = await updateResponse.Content.ReadFromJsonAsync<TeacherDto>();
        Assert.NotNull(updated);
        Assert.Equal(created.Id, updated.Id);
        Assert.Equal("Sensei Atualizado", updated.FullName);
        Assert.False(updated.IsActive);
        Assert.Equal("+5511988887777", updated.PhoneWhatsapp);
        Assert.Equal(2, updated.Modalities.Count);
        Assert.Contains(updated.Modalities, m => m.Id == muayThai.Id);
        Assert.Contains(updated.Modalities, m => m.Id == boxe.Id);
        Assert.DoesNotContain(updated.Modalities, m => m.Id == jiuJitsu.Id);

        var listResponse = await client.GetAsync("/api/teachers");
        Assert.Equal(HttpStatusCode.OK, listResponse.StatusCode);
        var listed = await listResponse.Content.ReadFromJsonAsync<List<TeacherDto>>();
        Assert.NotNull(listed);
        var persisted = Assert.Single(listed, t => t.Id == created.Id);
        Assert.Equal("Sensei Atualizado", persisted.FullName);
        Assert.False(persisted.IsActive);
        Assert.Equal("+5511988887777", persisted.PhoneWhatsapp);
        Assert.Equal(2, persisted.Modalities.Count);
        Assert.Contains(persisted.Modalities, m => m.Id == muayThai.Id);
        Assert.Contains(persisted.Modalities, m => m.Id == boxe.Id);
    }

    [Fact]
    public async Task CreateModality_AsAdmin_CreatesCustomModality()
    {
        await SeedAcademyWithAdminAsync(
            slug: "dojo-custom-modality",
            adminEmail: "admin@custommod.test",
            password: "AdminPassword!123");

        using var client = await CreateAuthenticatedClientAsync(
            "dojo-custom-modality",
            "admin@custommod.test",
            "AdminPassword!123");

        var response = await client.PostAsJsonAsync(
            "/api/modalities",
            new CreateModalityRequest("Wrestling"));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);

        var created = await response.Content.ReadFromJsonAsync<ModalityDto>();
        Assert.NotNull(created);
        Assert.Equal("Wrestling", created.Name);
        Assert.True(created.IsActive);
    }

    [Fact]
    public async Task CreateTeacher_WithDuplicateEmail_Returns409Conflict()
    {
        await SeedAcademyWithAdminAsync(
            slug: "dojo-dup-teacher",
            adminEmail: "admin@dupteacher.test",
            password: "AdminPassword!123");

        using var client = await CreateAuthenticatedClientAsync(
            "dojo-dup-teacher",
            "admin@dupteacher.test",
            "AdminPassword!123");

        var response = await client.PostAsJsonAsync(
            "/api/teachers",
            new CreateTeacherRequest(
                FullName: "Duplicado",
                Email: "ADMIN@DUPTEACHER.TEST",
                Cpf: null,
                PhoneWhatsapp: null,
                Password: "TeacherPassword!123",
                ModalityIds: []));

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);

        var error = await response.Content.ReadFromJsonAsync<ApiError>();
        Assert.NotNull(error);
        Assert.Equal("EMAIL_ALREADY_EXISTS", error.ErrorCode);
    }

    [Fact]
    public async Task UpdateTeacher_FromAnotherAcademy_Returns404NotFound()
    {
        await SeedAcademyWithAdminAsync(
            slug: "dojo-iso-a",
            adminEmail: "admin@isoa.test",
            password: "AdminPassword!123");

        var (academyB, _) = await SeedAcademyWithAdminAsync(
            slug: "dojo-iso-b",
            adminEmail: "admin@isob.test",
            password: "AdminPassword!123");

        Guid teacherBId;
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var userB = new User
            {
                Id = Guid.NewGuid(),
                AcademyId = academyB.Id,
                Email = "prof@isob.test",
                PasswordHash = BCrypt.Net.BCrypt.HashPassword("Pass!123"),
                Role = UserRole.Teacher,
                IsActive = true
            };
            var teacherB = new Teacher
            {
                Id = Guid.NewGuid(),
                AcademyId = academyB.Id,
                UserId = userB.Id,
                FullName = "Professor B",
                IsActive = true
            };
            db.Users.Add(userB);
            db.Teachers.Add(teacherB);
            await db.SaveChangesAsync();
            teacherBId = teacherB.Id;
        }

        using var clientA = await CreateAuthenticatedClientAsync(
            "dojo-iso-a",
            "admin@isoa.test",
            "AdminPassword!123");

        var response = await clientA.PutAsJsonAsync(
            $"/api/teachers/{teacherBId}",
            new UpdateTeacherRequest(
                FullName: "Tentativa Cross-Tenant",
                IsActive: false,
                PhoneWhatsapp: null,
                ModalityIds: []));

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);

        var error = await response.Content.ReadFromJsonAsync<ApiError>();
        Assert.NotNull(error);
        Assert.Equal("TEACHER_NOT_FOUND", error.ErrorCode);
    }

    [Fact]
    public async Task UpdateTeacher_RetainingExistingModality_SucceedsWithoutConflict()
    {
        await SeedAcademyWithAdminAsync(
            slug: "dojo-retain-modality",
            adminEmail: "admin@retainmod.test",
            password: "AdminPassword!123");

        using var client = await CreateAuthenticatedClientAsync(
            "dojo-retain-modality",
            "admin@retainmod.test",
            "AdminPassword!123");

        var modalitiesResponse = await client.GetAsync("/api/modalities");
        Assert.Equal(HttpStatusCode.OK, modalitiesResponse.StatusCode);
        var modalities = await modalitiesResponse.Content.ReadFromJsonAsync<List<ModalityDto>>();
        Assert.NotNull(modalities);

        var jiuJitsu = modalities.Single(m => m.Name == "Jiu-Jitsu");
        var muayThai = modalities.Single(m => m.Name == "Muay Thai");

        var createResponse = await client.PostAsJsonAsync(
            "/api/teachers",
            new CreateTeacherRequest(
                FullName: "Mestre Retain",
                Email: "retain@retainmod.test",
                Cpf: null,
                PhoneWhatsapp: "+5511911112222",
                Password: "TeacherPassword!123",
                ModalityIds: [jiuJitsu.Id]));

        Assert.Equal(HttpStatusCode.Created, createResponse.StatusCode);
        var created = await createResponse.Content.ReadFromJsonAsync<TeacherDto>();
        Assert.NotNull(created);

        // Retain Jiu-Jitsu while adding Muay Thai
        var updateResponse = await client.PutAsJsonAsync(
            $"/api/teachers/{created.Id}",
            new UpdateTeacherRequest(
                FullName: "Mestre Retain Atualizado",
                IsActive: true,
                PhoneWhatsapp: "+5511933334444",
                ModalityIds: [jiuJitsu.Id, muayThai.Id]));

        Assert.Equal(HttpStatusCode.OK, updateResponse.StatusCode);

        var updated = await updateResponse.Content.ReadFromJsonAsync<TeacherDto>();
        Assert.NotNull(updated);
        Assert.Equal("Mestre Retain Atualizado", updated.FullName);
        Assert.True(updated.IsActive);
        Assert.Equal(2, updated.Modalities.Count);
        Assert.Contains(updated.Modalities, m => m.Id == jiuJitsu.Id);
        Assert.Contains(updated.Modalities, m => m.Id == muayThai.Id);

        // Verify persisted state
        var listResponse = await client.GetAsync("/api/teachers");
        Assert.Equal(HttpStatusCode.OK, listResponse.StatusCode);
        var listed = await listResponse.Content.ReadFromJsonAsync<List<TeacherDto>>();
        Assert.NotNull(listed);
        var persisted = Assert.Single(listed, t => t.Id == created.Id);
        Assert.Equal(2, persisted.Modalities.Count);
        Assert.Contains(persisted.Modalities, m => m.Id == jiuJitsu.Id);
        Assert.Contains(persisted.Modalities, m => m.Id == muayThai.Id);
    }

    [Fact]
    public async Task GetPublicModalities_SeedsOfficialElevenModalities_AndReturns404ForUnknownSlug()
    {
        await SeedAcademyWithAdminAsync(
            slug: "dojo-public-modalities",
            adminEmail: "admin@publicmod.test",
            password: "AdminPassword!123");

        using var client = _factory.CreateClient();

        var response = await client.GetAsync("/api/public/academies/DOJO-PUBLIC-MODALITIES/modalities");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var modalities = await response.Content.ReadFromJsonAsync<List<ModalityDto>>();
        Assert.NotNull(modalities);
        Assert.Equal(11, modalities.Count);
        Assert.Contains(modalities, m => m.Name == "Jiu-Jitsu" && m.IsActive && m.Id != Guid.Empty);
        Assert.Contains(modalities, m => m.Name == "Muay Thai" && m.IsActive && m.Id != Guid.Empty);

        var notFoundResponse = await client.GetAsync("/api/public/academies/slug-inexistente/modalities");
        Assert.Equal(HttpStatusCode.NotFound, notFoundResponse.StatusCode);

        var error = await notFoundResponse.Content.ReadFromJsonAsync<ApiError>();
        Assert.NotNull(error);
        Assert.Equal("ACADEMY_NOT_FOUND", error.ErrorCode);
    }
}
