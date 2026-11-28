using DojoMaster.Domain.Entities;
using DojoMaster.Services.Abstractions;
using DojoMaster.Services.Abstractions.Repositories;
using DojoMaster.Services.Common;
using DojoMaster.Services.DTOs;

namespace DojoMaster.Services.Services;

public interface IPlanService
{
    Task<ServiceResult<PlanDto>> CreateAsync(CreatePlanRequest request, CancellationToken ct = default);
    Task<ServiceResult<IReadOnlyList<PlanDto>>> ListAsync(CancellationToken ct = default);
    Task<ServiceResult<PlanDto>> UpdateAsync(Guid id, UpdatePlanRequest request, CancellationToken ct = default);
}

public sealed class PlanService(
    ITenantContext tenantContext,
    IPlanRepository planRepository,
    IUnitOfWork unitOfWork) : IPlanService
{
    public async Task<ServiceResult<PlanDto>> CreateAsync(
        CreatePlanRequest request,
        CancellationToken ct = default)
    {
        if (tenantContext.AcademyId is not Guid academyId)
        {
            return ServiceResult<PlanDto>.Forbidden();
        }

        if (request is null)
        {
            return ServiceResult<PlanDto>.BadRequest(
                "INVALID_REQUEST",
                "Dados do plano inválidos.");
        }

        var trimmedName = request.Name?.Trim();
        var finePercent = request.FinePercent ?? 2.0m;
        var interestPercentMonth = request.InterestPercentMonth ?? 1.0m;

        if (string.IsNullOrWhiteSpace(trimmedName)
            || trimmedName.Length > 150
            || !Enum.IsDefined(request.PlanType)
            || request.AmountCents < 0
            || finePercent is < 0 or > 100
            || interestPercentMonth is < 0 or > 100)
        {
            return ServiceResult<PlanDto>.BadRequest(
                "INVALID_REQUEST",
                "Dados do plano inválidos.");
        }

        var plan = new Plan
        {
            AcademyId = academyId,
            Name = trimmedName,
            PlanType = request.PlanType,
            AmountCents = request.AmountCents,
            FinePercent = finePercent,
            InterestPercentMonth = interestPercentMonth,
            IsActive = true
        };

        planRepository.Add(plan);
        await unitOfWork.SaveChangesAsync(ct);

        return ServiceResult<PlanDto>.Created(ToDto(plan), $"/api/plans/{plan.Id}");
    }

    public async Task<ServiceResult<IReadOnlyList<PlanDto>>> ListAsync(
        CancellationToken ct = default)
    {
        if (tenantContext.AcademyId is null)
        {
            return ServiceResult<IReadOnlyList<PlanDto>>.Forbidden();
        }

        var plans = await planRepository.ListOrderedNoTrackingAsync(ct);
        var result = plans.Select(ToDto).ToList();
        return ServiceResult<IReadOnlyList<PlanDto>>.Ok(result);
    }

    public async Task<ServiceResult<PlanDto>> UpdateAsync(
        Guid id,
        UpdatePlanRequest request,
        CancellationToken ct = default)
    {
        if (tenantContext.AcademyId is null)
        {
            return ServiceResult<PlanDto>.Forbidden();
        }

        if (request is null)
        {
            return ServiceResult<PlanDto>.BadRequest(
                "INVALID_REQUEST",
                "Dados do plano inválidos.");
        }

        var trimmedName = request.Name?.Trim();

        if (string.IsNullOrWhiteSpace(trimmedName)
            || trimmedName.Length > 150
            || !Enum.IsDefined(request.PlanType)
            || request.AmountCents < 0
            || request.FinePercent is < 0 or > 100
            || request.InterestPercentMonth is < 0 or > 100)
        {
            return ServiceResult<PlanDto>.BadRequest(
                "INVALID_REQUEST",
                "Dados do plano inválidos.");
        }

        var plan = await planRepository.GetByIdAsync(id, ct);
        if (plan is null)
        {
            return ServiceResult<PlanDto>.NotFound("PLAN_NOT_FOUND", "Plano não encontrado.");
        }

        plan.Name = trimmedName;
        plan.PlanType = request.PlanType;
        plan.AmountCents = request.AmountCents;
        if (request.FinePercent.HasValue)
        {
            plan.FinePercent = request.FinePercent.Value;
        }

        if (request.InterestPercentMonth.HasValue)
        {
            plan.InterestPercentMonth = request.InterestPercentMonth.Value;
        }

        if (request.IsActive.HasValue)
        {
            plan.IsActive = request.IsActive.Value;
        }

        await unitOfWork.SaveChangesAsync(ct);

        return ServiceResult<PlanDto>.Ok(ToDto(plan));
    }

    internal static PlanDto ToDto(Plan plan) =>
        new(
            plan.Id,
            plan.Name,
            plan.PlanType,
            plan.AmountCents,
            plan.FinePercent,
            plan.InterestPercentMonth,
            plan.IsActive,
            plan.CreatedAtUtc);
}
