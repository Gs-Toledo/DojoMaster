using DojoMaster.Api.Common;
using DojoMaster.Api.Data;
using DojoMaster.Api.Data.Entities;
using Microsoft.EntityFrameworkCore;

namespace DojoMaster.Api.Features.Teachers;

public sealed record ModalityDto(Guid Id, string Name, bool IsActive);

public sealed record TeacherDto(
    Guid Id,
    Guid UserId,
    string FullName,
    string Email,
    string? PhoneWhatsapp,
    bool IsActive,
    IReadOnlyList<ModalityDto> Modalities);

public sealed record CreateModalityRequest(string Name);

public sealed record CreateTeacherRequest(
    string FullName,
    string Email,
    string? Cpf,
    string? PhoneWhatsapp,
    string Password,
    IReadOnlyList<Guid> ModalityIds);

public sealed record UpdateTeacherRequest(
    string FullName,
    bool IsActive,
    string? PhoneWhatsapp,
    IReadOnlyList<Guid> ModalityIds);

public static class TeacherEndpoints
{
    public static IEndpointRouteBuilder MapTeacherEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet("/api/modalities", async (
            ITenantContext tenantContext,
            AppDbContext db,
            CancellationToken cancellationToken) =>
        {
            if (tenantContext.AcademyId is not Guid academyId)
            {
                return Results.Json(
                    new ApiError("FORBIDDEN", "Você não tem permissão para acessar este recurso."),
                    statusCode: StatusCodes.Status403Forbidden);
            }

            var hasAny = await db.Modalities.AnyAsync(cancellationToken);
            if (!hasAny)
            {
                var seeded = ModalityCatalog.Defaults.Select(name => new Modality
                {
                    AcademyId = academyId,
                    Name = name,
                    IsActive = true
                });

                db.Modalities.AddRange(seeded);
                await db.SaveChangesAsync(cancellationToken);
            }

            var modalities = await db.Modalities
                .AsNoTracking()
                .Where(m => m.IsActive)
                .OrderBy(m => m.Name)
                .Select(m => new ModalityDto(m.Id, m.Name, m.IsActive))
                .ToListAsync(cancellationToken);

            return Results.Ok(modalities);
        })
        .RequireAuthorization("Authenticated")
        .WithName("GetModalities");

        app.MapPost("/api/modalities", async (
            CreateModalityRequest request,
            ITenantContext tenantContext,
            AppDbContext db,
            CancellationToken cancellationToken) =>
        {
            if (tenantContext.AcademyId is not Guid academyId)
            {
                return Results.Json(
                    new ApiError("FORBIDDEN", "Você não tem permissão para acessar este recurso."),
                    statusCode: StatusCodes.Status403Forbidden);
            }

            var trimmedName = request.Name?.Trim();
            if (string.IsNullOrWhiteSpace(trimmedName))
            {
                return Results.BadRequest(
                    new ApiError("INVALID_MODALITY_NAME", "Nome da modalidade é obrigatório."));
            }

            var normalizedLower = trimmedName.ToLowerInvariant();
            var exists = await db.Modalities
                .AnyAsync(m => m.Name.ToLower() == normalizedLower, cancellationToken);

            if (exists)
            {
                return Results.Conflict(
                    new ApiError("MODALITY_ALREADY_EXISTS", "Já existe uma modalidade com este nome."));
            }

            var modality = new Modality
            {
                AcademyId = academyId,
                Name = trimmedName,
                IsActive = true
            };

            db.Modalities.Add(modality);
            await db.SaveChangesAsync(cancellationToken);

            var dto = new ModalityDto(modality.Id, modality.Name, modality.IsActive);
            return Results.Created($"/api/modalities/{modality.Id}", dto);
        })
        .RequireAuthorization("AdminOnly")
        .WithName("CreateModality");

        app.MapPost("/api/teachers", async (
            CreateTeacherRequest request,
            ITenantContext tenantContext,
            AppDbContext db,
            CancellationToken cancellationToken) =>
        {
            if (tenantContext.AcademyId is not Guid academyId)
            {
                return Results.Json(
                    new ApiError("FORBIDDEN", "Você não tem permissão para acessar este recurso."),
                    statusCode: StatusCodes.Status403Forbidden);
            }

            var fullName = request.FullName?.Trim();
            var email = request.Email?.Trim().ToLowerInvariant();

            if (string.IsNullOrWhiteSpace(fullName)
                || string.IsNullOrWhiteSpace(email)
                || string.IsNullOrEmpty(request.Password))
            {
                return Results.BadRequest(
                    new ApiError("INVALID_REQUEST", "Nome completo, e-mail e senha são obrigatórios."));
            }

            var emailExists = await db.Users
                .AnyAsync(
                    u => u.AcademyId == academyId && u.Email.ToLower() == email,
                    cancellationToken);

            if (emailExists)
            {
                return Results.Conflict(
                    new ApiError("EMAIL_ALREADY_EXISTS", "Já existe um usuário cadastrado com este e-mail."));
            }

            string? normalizedCpf = null;
            if (!string.IsNullOrWhiteSpace(request.Cpf))
            {
                var digits = new string(request.Cpf.Where(char.IsDigit).ToArray());
                normalizedCpf = string.IsNullOrEmpty(digits) ? null : digits;

                if (normalizedCpf is not null)
                {
                    var cpfExists = await db.Users
                        .AnyAsync(
                            u => u.AcademyId == academyId && u.Cpf == normalizedCpf,
                            cancellationToken);

                    if (cpfExists)
                    {
                        return Results.Conflict(
                            new ApiError("CPF_ALREADY_EXISTS", "Já existe um usuário cadastrado com este CPF."));
                    }
                }
            }

            var distinctModalityIds = (request.ModalityIds ?? [])
                .Distinct()
                .ToList();

            var modalities = distinctModalityIds.Count == 0
                ? new List<Modality>()
                : await db.Modalities
                    .Where(m => distinctModalityIds.Contains(m.Id))
                    .ToListAsync(cancellationToken);

            if (modalities.Count != distinctModalityIds.Count)
            {
                return Results.BadRequest(
                    new ApiError("INVALID_MODALITY", "Uma ou mais modalidades informadas são inválidas."));
            }

            var user = new User
            {
                AcademyId = academyId,
                FullName = fullName,
                Email = email,
                Cpf = normalizedCpf,
                PhoneWhatsapp = string.IsNullOrWhiteSpace(request.PhoneWhatsapp)
                    ? null
                    : request.PhoneWhatsapp.Trim(),
                PasswordHash = BCrypt.Net.BCrypt.HashPassword(request.Password),
                Role = UserRole.Teacher,
                IsActive = true
            };

            var teacher = new Teacher
            {
                AcademyId = academyId,
                UserId = user.Id,
                FullName = fullName,
                IsActive = true
            };

            foreach (var modality in modalities)
            {
                teacher.TeacherModalities.Add(new TeacherModality
                {
                    TeacherId = teacher.Id,
                    ModalityId = modality.Id
                });
            }

            db.Users.Add(user);
            db.Teachers.Add(teacher);
            await db.SaveChangesAsync(cancellationToken);

            var dto = new TeacherDto(
                teacher.Id,
                user.Id,
                teacher.FullName,
                user.Email,
                user.PhoneWhatsapp,
                teacher.IsActive,
                modalities
                    .OrderBy(m => m.Name)
                    .Select(m => new ModalityDto(m.Id, m.Name, m.IsActive))
                    .ToList());

            return Results.Created($"/api/teachers/{teacher.Id}", dto);
        })
        .RequireAuthorization("AdminOnly")
        .WithName("CreateTeacher");

        app.MapGet("/api/teachers", async (
            ITenantContext tenantContext,
            AppDbContext db,
            CancellationToken cancellationToken) =>
        {
            if (tenantContext.AcademyId is null)
            {
                return Results.Json(
                    new ApiError("FORBIDDEN", "Você não tem permissão para acessar este recurso."),
                    statusCode: StatusCodes.Status403Forbidden);
            }

            var teachers = await db.Teachers
                .AsNoTracking()
                .Include(t => t.User)
                .Include(t => t.TeacherModalities)
                    .ThenInclude(tm => tm.Modality)
                .OrderBy(t => t.FullName)
                .ToListAsync(cancellationToken);

            var result = teachers.Select(ToDto).ToList();
            return Results.Ok(result);
        })
        .RequireAuthorization("Authenticated")
        .WithName("GetTeachers");

        app.MapPut("/api/teachers/{id:guid}", async (
            Guid id,
            UpdateTeacherRequest request,
            ITenantContext tenantContext,
            AppDbContext db,
            CancellationToken cancellationToken) =>
        {
            if (tenantContext.AcademyId is null)
            {
                return Results.Json(
                    new ApiError("FORBIDDEN", "Você não tem permissão para acessar este recurso."),
                    statusCode: StatusCodes.Status403Forbidden);
            }

            var fullName = request.FullName?.Trim();
            if (string.IsNullOrWhiteSpace(fullName))
            {
                return Results.BadRequest(
                    new ApiError("INVALID_REQUEST", "Nome completo é obrigatório."));
            }

            var teacher = await db.Teachers
                .Include(t => t.User)
                .Include(t => t.TeacherModalities)
                .FirstOrDefaultAsync(t => t.Id == id, cancellationToken);

            if (teacher is null)
            {
                return Results.NotFound(
                    new ApiError("TEACHER_NOT_FOUND", "Professor não encontrado."));
            }

            var distinctModalityIds = (request.ModalityIds ?? [])
                .Distinct()
                .ToList();

            var modalities = distinctModalityIds.Count == 0
                ? new List<Modality>()
                : await db.Modalities
                    .Where(m => distinctModalityIds.Contains(m.Id))
                    .ToListAsync(cancellationToken);

            if (modalities.Count != distinctModalityIds.Count)
            {
                return Results.BadRequest(
                    new ApiError("INVALID_MODALITY", "Uma ou mais modalidades informadas são inválidas."));
            }

            teacher.FullName = fullName;
            teacher.IsActive = request.IsActive;

            if (teacher.User is not null)
            {
                teacher.User.FullName = fullName;
                teacher.User.PhoneWhatsapp = string.IsNullOrWhiteSpace(request.PhoneWhatsapp)
                    ? null
                    : request.PhoneWhatsapp.Trim();
                teacher.User.IsActive = request.IsActive;
            }

            var desiredModalityIds = distinctModalityIds.ToHashSet();
            var toRemove = teacher.TeacherModalities
                .Where(tm => !desiredModalityIds.Contains(tm.ModalityId))
                .ToList();

            foreach (var link in toRemove)
            {
                teacher.TeacherModalities.Remove(link);
                db.TeacherModalities.Remove(link);
            }

            var existingModalityIds = teacher.TeacherModalities
                .Select(tm => tm.ModalityId)
                .ToHashSet();

            foreach (var modality in modalities)
            {
                if (!existingModalityIds.Contains(modality.Id))
                {
                    teacher.TeacherModalities.Add(new TeacherModality
                    {
                        TeacherId = teacher.Id,
                        ModalityId = modality.Id
                    });
                }
            }

            await db.SaveChangesAsync(cancellationToken);

            var dto = new TeacherDto(
                teacher.Id,
                teacher.UserId,
                teacher.FullName,
                teacher.User?.Email ?? string.Empty,
                teacher.User?.PhoneWhatsapp,
                teacher.IsActive,
                modalities
                    .OrderBy(m => m.Name)
                    .Select(m => new ModalityDto(m.Id, m.Name, m.IsActive))
                    .ToList());

            return Results.Ok(dto);
        })
        .RequireAuthorization("AdminOnly")
        .WithName("UpdateTeacher");

        return app;
    }

    private static TeacherDto ToDto(Teacher teacher) =>
        new(
            teacher.Id,
            teacher.UserId,
            teacher.FullName,
            teacher.User?.Email ?? string.Empty,
            teacher.User?.PhoneWhatsapp,
            teacher.IsActive,
            teacher.TeacherModalities
                .Where(tm => tm.Modality is not null)
                .Select(tm => tm.Modality!)
                .OrderBy(m => m.Name)
                .Select(m => new ModalityDto(m.Id, m.Name, m.IsActive))
                .ToList());
}
