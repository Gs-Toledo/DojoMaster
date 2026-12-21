using System.Security.Cryptography;
using System.Text;
using DojoMaster.Domain.Entities;
using DojoMaster.Domain.Enums;
using DojoMaster.Services.Abstractions;
using DojoMaster.Services.Abstractions.Repositories;
using DojoMaster.Services.Common;
using Microsoft.Extensions.Configuration;

namespace DojoMaster.Services.Services;

public sealed record BootstrapAdminRequest(
    string AcademyName,
    string AcademySlug,
    string AdminFullName,
    string AdminEmail,
    string AdminPassword,
    string? AdminPhoneWhatsapp = null);

public sealed record BootstrapAdminResponse(
    Guid AcademyId,
    string AcademySlug,
    Guid AdminUserId,
    string AdminEmail);

public interface IBootstrapService
{
    Task<ServiceResult<BootstrapAdminResponse>> BootstrapFirstAdminAsync(
        string? providedToken,
        BootstrapAdminRequest request,
        CancellationToken ct = default);
}

public sealed class BootstrapService(
    IAcademyRepository academyRepository,
    IUserRepository userRepository,
    IConfiguration configuration,
    IUnitOfWork unitOfWork) : IBootstrapService
{
    public async Task<ServiceResult<BootstrapAdminResponse>> BootstrapFirstAdminAsync(
        string? providedToken,
        BootstrapAdminRequest request,
        CancellationToken ct = default)
    {
        var configuredToken = configuration["Bootstrap:Token"];
        if (string.IsNullOrWhiteSpace(configuredToken) || configuredToken.Trim().Length < 24)
        {
            return ServiceResult<BootstrapAdminResponse>.Fail(
                HttpStatus.Forbidden,
                "BOOTSTRAP_DISABLED",
                "O bootstrap administrativo não está habilitado neste ambiente.");
        }

        if (string.IsNullOrWhiteSpace(providedToken)
            || !FixedTimeEquals(configuredToken.Trim(), providedToken.Trim()))
        {
            return ServiceResult<BootstrapAdminResponse>.Fail(
                HttpStatus.Forbidden,
                "INVALID_BOOTSTRAP_TOKEN",
                "Token de bootstrap inválido.");
        }

        if (await userRepository.AnyAdminExistsIgnoreFiltersAsync(ct))
        {
            return ServiceResult<BootstrapAdminResponse>.Conflict(
                "BOOTSTRAP_ALREADY_COMPLETED",
                "O administrador inicial já foi configurado.");
        }

        var academyName = PasswordPolicy.Sanitize(request.AcademyName);
        var academySlug = PasswordPolicy.Sanitize(request.AcademySlug).ToLowerInvariant();
        var adminName = PasswordPolicy.Sanitize(request.AdminFullName);
        var adminEmail = PasswordPolicy.Sanitize(request.AdminEmail).Replace(" ", string.Empty).ToLowerInvariant();
        var adminPassword = PasswordPolicy.Sanitize(request.AdminPassword);

        if (string.IsNullOrWhiteSpace(academyName)
            || string.IsNullOrWhiteSpace(academySlug)
            || string.IsNullOrWhiteSpace(adminName)
            || string.IsNullOrWhiteSpace(adminEmail)
            || !adminEmail.Contains('@'))
        {
            return ServiceResult<BootstrapAdminResponse>.BadRequest(
                "INVALID_REQUEST",
                "Informe nome da academia, identificador, nome e e-mail válidos do administrador.");
        }

        var (isValidPassword, errorCode, errorMessage) = PasswordPolicy.ValidateStrongPassword(adminPassword);
        if (!isValidPassword)
        {
            return ServiceResult<BootstrapAdminResponse>.BadRequest(errorCode!, errorMessage!);
        }

        var existingAcademy = await academyRepository.GetBySlugIgnoreFiltersNoTrackingAsync(academySlug, ct);
        if (existingAcademy is not null)
        {
            return ServiceResult<BootstrapAdminResponse>.Conflict(
                "ACADEMY_SLUG_ALREADY_EXISTS",
                "Já existe uma academia cadastrada com este identificador.");
        }

        var academy = new Academy
        {
            Id = Guid.NewGuid(),
            Name = academyName,
            Slug = academySlug,
            PrimaryColor = "#B91C1C",
            SecondaryColor = "#1E293B"
        };

        var adminUser = new User
        {
            Id = Guid.NewGuid(),
            AcademyId = academy.Id,
            FullName = adminName,
            Email = adminEmail,
            PhoneWhatsapp = string.IsNullOrWhiteSpace(request.AdminPhoneWhatsapp)
                ? null
                : PasswordPolicy.Sanitize(request.AdminPhoneWhatsapp),
            PasswordHash = BCrypt.Net.BCrypt.HashPassword(adminPassword),
            Role = UserRole.Admin,
            IsActive = true,
            CreatedAtUtc = DateTime.UtcNow
        };

        academyRepository.Add(academy);
        userRepository.Add(adminUser);
        await unitOfWork.SaveChangesAsync(ct);

        return ServiceResult<BootstrapAdminResponse>.Created(
            new BootstrapAdminResponse(academy.Id, academy.Slug, adminUser.Id, adminUser.Email));
    }

    private static bool FixedTimeEquals(string expected, string actual)
    {
        var expectedBytes = Encoding.UTF8.GetBytes(expected);
        var actualBytes = Encoding.UTF8.GetBytes(actual);
        return CryptographicOperations.FixedTimeEquals(expectedBytes, actualBytes);
    }
}
