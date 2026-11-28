using DojoMaster.Domain.Entities;
using DojoMaster.Domain.Rules;
using DojoMaster.Services.Abstractions;
using DojoMaster.Services.Abstractions.Repositories;
using DojoMaster.Services.Common;
using DojoMaster.Services.DTOs;

namespace DojoMaster.Services.Services;

public interface IModalityService
{
    Task<ServiceResult<IReadOnlyList<ModalityDto>>> ListModalitiesAsync(
        CancellationToken ct = default);

    Task<ServiceResult<IReadOnlyList<ModalityDto>>> ListPublicModalitiesBySlugAsync(
        string slug,
        CancellationToken ct = default);

    Task<ServiceResult<ModalityDto>> CreateModalityAsync(
        CreateModalityRequest request,
        CancellationToken ct = default);
}

public sealed class ModalityService(
    ITenantContext tenantContext,
    IAcademyRepository academyRepository,
    IModalityRepository modalityRepository,
    IUnitOfWork unitOfWork) : IModalityService
{
    public async Task<ServiceResult<IReadOnlyList<ModalityDto>>> ListModalitiesAsync(
        CancellationToken ct = default)
    {
        if (tenantContext.AcademyId is not Guid academyId)
        {
            return ServiceResult<IReadOnlyList<ModalityDto>>.Forbidden();
        }

        var hasAny = await modalityRepository.AnyAsync(ct);
        if (!hasAny)
        {
            var seeded = ModalityCatalog.Defaults.Select(name => new Modality
            {
                AcademyId = academyId,
                Name = name,
                IsActive = true
            });

            modalityRepository.AddRange(seeded);
            await unitOfWork.SaveChangesAsync(ct);
        }

        var modalities = await modalityRepository.ListActiveOrderedNoTrackingAsync(ct);
        var result = modalities
            .Select(m => new ModalityDto(m.Id, m.Name, m.IsActive))
            .ToList();

        return ServiceResult<IReadOnlyList<ModalityDto>>.Ok(result);
    }

    public async Task<ServiceResult<IReadOnlyList<ModalityDto>>> ListPublicModalitiesBySlugAsync(
        string slug,
        CancellationToken ct = default)
    {
        var normalizedSlug = slug.Trim().ToLowerInvariant();
        var academy = await academyRepository.GetBySlugIgnoreFiltersNoTrackingAsync(normalizedSlug, ct);
        if (academy is null)
        {
            return ServiceResult<IReadOnlyList<ModalityDto>>.NotFound(
                "ACADEMY_NOT_FOUND",
                "Academia não encontrada.");
        }

        var hasAny = await modalityRepository.AnyByAcademyIgnoreFiltersAsync(academy.Id, ct);
        if (!hasAny)
        {
            var seeded = ModalityCatalog.Defaults.Select(name => new Modality
            {
                AcademyId = academy.Id,
                Name = name,
                IsActive = true
            });

            modalityRepository.AddRange(seeded);
            await unitOfWork.SaveChangesAsync(ct);
        }

        var modalities = await modalityRepository.ListActiveByAcademyOrderedIgnoreFiltersNoTrackingAsync(academy.Id, ct);
        var result = modalities
            .Select(m => new ModalityDto(m.Id, m.Name, m.IsActive))
            .ToList();

        return ServiceResult<IReadOnlyList<ModalityDto>>.Ok(result);
    }

    public async Task<ServiceResult<ModalityDto>> CreateModalityAsync(
        CreateModalityRequest request,
        CancellationToken ct = default)
    {
        if (tenantContext.AcademyId is not Guid academyId)
        {
            return ServiceResult<ModalityDto>.Forbidden();
        }

        var trimmedName = request.Name?.Trim();
        if (string.IsNullOrWhiteSpace(trimmedName))
        {
            return ServiceResult<ModalityDto>.BadRequest(
                "INVALID_MODALITY_NAME",
                "Nome da modalidade é obrigatório.");
        }

        var normalizedLower = trimmedName.ToLowerInvariant();
        var exists = await modalityRepository.ExistsByNameLowerAsync(normalizedLower, ct);
        if (exists)
        {
            return ServiceResult<ModalityDto>.Conflict(
                "MODALITY_ALREADY_EXISTS",
                "Já existe uma modalidade com este nome.");
        }

        var modality = new Modality
        {
            AcademyId = academyId,
            Name = trimmedName,
            IsActive = true
        };

        modalityRepository.Add(modality);
        await unitOfWork.SaveChangesAsync(ct);

        var dto = new ModalityDto(modality.Id, modality.Name, modality.IsActive);
        return ServiceResult<ModalityDto>.Created(dto, $"/api/modalities/{modality.Id}");
    }
}
