using System.Security.Cryptography;
using System.Text;
using DojoMaster.Domain.Entities;
using DojoMaster.Domain.Enums;
using DojoMaster.Services.Abstractions;
using DojoMaster.Services.Abstractions.Repositories;
using DojoMaster.Services.Common;
using DojoMaster.Services.DTOs;
using Microsoft.Extensions.Configuration;

namespace DojoMaster.Services.Services;

public interface IPlatformService
{
    Task<ServiceResult<PlatformAdminResponse>> BootstrapSuperAdminAsync(
        string? providedToken,
        PlatformBootstrapRequest request,
        CancellationToken ct = default);

    Task<ServiceResult<AuthTokenResponse>> LoginAsync(
        PlatformLoginRequest request,
        CancellationToken ct = default);

    Task<ServiceResult<IReadOnlyList<PlatformAcademyDto>>> ListAcademiesAsync(
        CancellationToken ct = default);

    Task<ServiceResult<PlatformCreateAcademyResponse>> CreateAcademyWithManagerAsync(
        PlatformCreateAcademyRequest request,
        CancellationToken ct = default);

    Task<ServiceResult<PlatformAcademyDto>> UpdateAcademyStatusAsync(
        Guid academyId,
        UpdateAcademyStatusRequest request,
        CancellationToken ct = default);
}

public sealed class PlatformService(
    IAcademyRepository academyRepository,
    IUserRepository userRepository,
    IJwtTokenService tokenService,
    IConfiguration configuration,
    IUnitOfWork unitOfWork) : IPlatformService
{
    public async Task<ServiceResult<PlatformAdminResponse>> BootstrapSuperAdminAsync(
        string? providedToken,
        PlatformBootstrapRequest request,
        CancellationToken ct = default)
    {
        var configuredToken = configuration["Bootstrap:Token"];
        if (string.IsNullOrWhiteSpace(configuredToken) || configuredToken.Trim().Length < 24)
        {
            return ServiceResult<PlatformAdminResponse>.Fail(
                HttpStatus.Forbidden,
                "BOOTSTRAP_DISABLED",
                "O bootstrap administrativo não está habilitado neste ambiente.");
        }

        if (string.IsNullOrWhiteSpace(providedToken)
            || !FixedTimeEquals(configuredToken.Trim(), providedToken.Trim()))
        {
            return ServiceResult<PlatformAdminResponse>.Fail(
                HttpStatus.Forbidden,
                "INVALID_BOOTSTRAP_TOKEN",
                "Token de bootstrap inválido.");
        }

        if (await userRepository.AnySuperAdminExistsIgnoreFiltersAsync(ct))
        {
            return ServiceResult<PlatformAdminResponse>.Conflict(
                "PLATFORM_BOOTSTRAP_ALREADY_COMPLETED",
                "O administrador global da plataforma já foi configurado.");
        }

        var fullName = PasswordPolicy.Sanitize(request.FullName);
        var email = PasswordPolicy.Sanitize(request.Email).Replace(" ", string.Empty).ToLowerInvariant();
        var password = PasswordPolicy.Sanitize(request.Password);

        if (string.IsNullOrWhiteSpace(fullName) || string.IsNullOrWhiteSpace(email) || !email.Contains('@'))
        {
            return ServiceResult<PlatformAdminResponse>.BadRequest(
                "INVALID_REQUEST",
                "Informe nome completo e e-mail válidos.");
        }

        var (isValidPassword, errorCode, errorMessage) = PasswordPolicy.ValidateStrongPassword(password);
        if (!isValidPassword)
        {
            return ServiceResult<PlatformAdminResponse>.BadRequest(errorCode!, errorMessage!);
        }

        var superAdmin = new User
        {
            Id = Guid.NewGuid(),
            AcademyId = null,
            FullName = fullName,
            Email = email,
            PasswordHash = BCrypt.Net.BCrypt.HashPassword(password),
            Role = UserRole.SuperAdmin,
            IsActive = true,
            MustChangePassword = false,
            CreatedAtUtc = DateTime.UtcNow
        };

        userRepository.Add(superAdmin);
        await unitOfWork.SaveChangesAsync(ct);

        return ServiceResult<PlatformAdminResponse>.Created(
            new PlatformAdminResponse(superAdmin.Id, superAdmin.FullName!, superAdmin.Email));
    }

    public async Task<ServiceResult<AuthTokenResponse>> LoginAsync(
        PlatformLoginRequest request,
        CancellationToken ct = default)
    {
        var email = PasswordPolicy.Sanitize(request.Email).Replace(" ", string.Empty).ToLowerInvariant();
        var password = PasswordPolicy.Sanitize(request.Password);

        if (string.IsNullOrWhiteSpace(email) || string.IsNullOrEmpty(password))
        {
            return ServiceResult<AuthTokenResponse>.Unauthorized(
                "INVALID_CREDENTIALS",
                "Credenciais inválidas.");
        }

        var superAdmin = await userRepository.GetActiveSuperAdminByEmailNoTrackingAsync(email, ct);
        if (superAdmin is null || !BCrypt.Net.BCrypt.Verify(password, superAdmin.PasswordHash))
        {
            return ServiceResult<AuthTokenResponse>.Unauthorized(
                "INVALID_CREDENTIALS",
                "Credenciais inválidas.");
        }

        var tokens = await tokenService.IssueTokensAsync(superAdmin, ct);
        return ServiceResult<AuthTokenResponse>.Ok(tokens);
    }

    public async Task<ServiceResult<IReadOnlyList<PlatformAcademyDto>>> ListAcademiesAsync(
        CancellationToken ct = default)
    {
        var academies = await academyRepository.ListAllIgnoreFiltersNoTrackingAsync(ct);
        var dtos = academies.Select(ToDto).ToList();
        return ServiceResult<IReadOnlyList<PlatformAcademyDto>>.Ok(dtos);
    }

    public async Task<ServiceResult<PlatformCreateAcademyResponse>> CreateAcademyWithManagerAsync(
        PlatformCreateAcademyRequest request,
        CancellationToken ct = default)
    {
        var name = PasswordPolicy.Sanitize(request.Name);
        var slug = PasswordPolicy.Sanitize(request.Slug).ToLowerInvariant();
        var managerName = PasswordPolicy.Sanitize(request.ManagerFullName);
        var managerEmail = PasswordPolicy.Sanitize(request.ManagerEmail).Replace(" ", string.Empty).ToLowerInvariant();

        if (string.IsNullOrWhiteSpace(name)
            || string.IsNullOrWhiteSpace(slug)
            || string.IsNullOrWhiteSpace(managerName)
            || string.IsNullOrWhiteSpace(managerEmail)
            || !managerEmail.Contains('@'))
        {
            return ServiceResult<PlatformCreateAcademyResponse>.BadRequest(
                "INVALID_REQUEST",
                "Informe nome da academia, slug, nome e e-mail válidos do gestor.");
        }

        var existingAcademy = await academyRepository.GetBySlugIgnoreFiltersNoTrackingAsync(slug, ct);
        if (existingAcademy is not null)
        {
            return ServiceResult<PlatformCreateAcademyResponse>.Conflict(
                "ACADEMY_SLUG_ALREADY_EXISTS",
                "Já existe uma academia cadastrada com este identificador.");
        }

        var academy = new Academy
        {
            Id = Guid.NewGuid(),
            Name = name,
            Slug = slug,
            PrimaryColor = string.IsNullOrWhiteSpace(request.PrimaryColor) ? "#B91C1C" : request.PrimaryColor.Trim(),
            SecondaryColor = string.IsNullOrWhiteSpace(request.SecondaryColor) ? "#1E293B" : request.SecondaryColor.Trim(),
            IsActive = true,
            CreatedAtUtc = DateTime.UtcNow
        };

        var tempPassword = GenerateTemporaryPassword();
        var manager = new User
        {
            Id = Guid.NewGuid(),
            AcademyId = academy.Id,
            FullName = managerName,
            Email = managerEmail,
            PhoneWhatsapp = string.IsNullOrWhiteSpace(request.ManagerPhoneWhatsapp)
                ? null
                : PasswordPolicy.Sanitize(request.ManagerPhoneWhatsapp),
            PasswordHash = BCrypt.Net.BCrypt.HashPassword(tempPassword),
            Role = UserRole.Admin,
            IsActive = true,
            MustChangePassword = true,
            CreatedAtUtc = DateTime.UtcNow
        };

        academyRepository.Add(academy);
        userRepository.Add(manager);
        await unitOfWork.SaveChangesAsync(ct);

        return ServiceResult<PlatformCreateAcademyResponse>.Created(
            new PlatformCreateAcademyResponse(
                ToDto(academy),
                manager.Id,
                manager.Email,
                tempPassword));
    }

    public async Task<ServiceResult<PlatformAcademyDto>> UpdateAcademyStatusAsync(
        Guid academyId,
        UpdateAcademyStatusRequest request,
        CancellationToken ct = default)
    {
        var academy = await academyRepository.GetByIdAsync(academyId, ct);
        if (academy is null)
        {
            return ServiceResult<PlatformAcademyDto>.NotFound(
                "ACADEMY_NOT_FOUND",
                "Academia não encontrada.");
        }

        academy.IsActive = request.IsActive;
        await unitOfWork.SaveChangesAsync(ct);

        return ServiceResult<PlatformAcademyDto>.Ok(ToDto(academy));
    }

    private static PlatformAcademyDto ToDto(Academy academy) =>
        new(
            academy.Id,
            academy.Name,
            academy.Slug,
            academy.IsActive,
            academy.PrimaryColor,
            academy.SecondaryColor,
            academy.CreatedAtUtc);

    private static bool FixedTimeEquals(string expected, string actual)
    {
        var expectedBytes = Encoding.UTF8.GetBytes(expected);
        var actualBytes = Encoding.UTF8.GetBytes(actual);
        return expectedBytes.Length == actualBytes.Length
            && CryptographicOperations.FixedTimeEquals(expectedBytes, actualBytes);
    }

    private static string GenerateTemporaryPassword()
    {
        const string letters = "ABCDEFGHJKLMNPQRSTUVWXYZabcdefghijkmnpqrstuvwxyz";
        const string digits = "23456789";
        Span<char> chars = stackalloc char[10];
        for (var i = 0; i < 6; i++)
        {
            chars[i] = letters[RandomNumberGenerator.GetInt32(letters.Length)];
        }

        for (var i = 6; i < 10; i++)
        {
            chars[i] = digits[RandomNumberGenerator.GetInt32(digits.Length)];
        }

        return new string(chars);
    }
}
