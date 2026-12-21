using DojoMaster.Domain.Entities;
using DojoMaster.Domain.Enums;
using DojoMaster.Services.Abstractions;
using DojoMaster.Services.Abstractions.Repositories;
using DojoMaster.Services.Common;
using DojoMaster.Services.DTOs;

namespace DojoMaster.Services.Services;

public interface ISubscriptionService
{
    Task<ServiceResult<SubscriptionDto>> CreateAsync(
        CreateSubscriptionRequest request,
        CancellationToken ct = default);

    Task<ServiceResult<IReadOnlyList<SubscriptionDto>>> ListAsync(
        Guid? studentId,
        CancellationToken ct = default);

    Task<ServiceResult<SubscriptionDto>> UpdateAsync(
        Guid id,
        UpdateSubscriptionRequest request,
        CancellationToken ct = default);

    Task<ServiceResult<SubscriptionDto>> CancelAsync(
        Guid id,
        CancelSubscriptionRequest? request,
        CancellationToken ct = default);
}

public sealed class SubscriptionService(
    ITenantContext tenantContext,
    IStudentRepository studentRepository,
    IPlanRepository planRepository,
    ISubscriptionRepository subscriptionRepository,
    IInvoiceRepository invoiceRepository,
    IPaymentGateway paymentGateway,
    IUnitOfWork unitOfWork) : ISubscriptionService
{
    public async Task<ServiceResult<SubscriptionDto>> CreateAsync(
        CreateSubscriptionRequest request,
        CancellationToken ct = default)
    {
        if (tenantContext.AcademyId is not Guid academyId)
        {
            return ServiceResult<SubscriptionDto>.Forbidden();
        }

        if (request is null
            || request.DueDay is < 1 or > 28
            || request.DiscountCents < 0
            || !Enum.IsDefined(request.PaymentMethod))
        {
            return ServiceResult<SubscriptionDto>.BadRequest(
                "INVALID_REQUEST",
                "Dados da assinatura inválidos. O dia de vencimento deve estar entre 1 e 28 e o desconto não pode ser negativo.");
        }

        if (request.PaymentMethod == PaymentMethodPreference.CreditCardRecurring
            && string.IsNullOrWhiteSpace(request.CreditCardToken))
        {
            return ServiceResult<SubscriptionDto>.BadRequest(
                "INVALID_REQUEST",
                "Token do cartão de crédito é obrigatório para assinatura recorrente.");
        }

        var student = await studentRepository.GetByIdWithDetailsAsync(request.StudentId, ct);
        if (student is null)
        {
            return ServiceResult<SubscriptionDto>.NotFound("STUDENT_NOT_FOUND", "Aluno não encontrado.");
        }

        if (student.Status == StudentStatus.Anonymized)
        {
            return ServiceResult<SubscriptionDto>.Conflict("ALREADY_ANONYMIZED", "Titular já anonimizado.");
        }

        if (student.Status != StudentStatus.Active)
        {
            return ServiceResult<SubscriptionDto>.Conflict(
                "STUDENT_NOT_ACTIVE",
                "Apenas alunos com matrícula ativa podem contratar assinaturas.");
        }

        if (student.IsExempt)
        {
            return ServiceResult<SubscriptionDto>.Conflict(
                "STUDENT_IS_EXEMPT",
                "Aluno bolsista/isento não pode receber assinaturas recorrentes.");
        }

        var plan = await planRepository.GetByIdNoTrackingAsync(request.PlanId, ct);
        if (plan is null)
        {
            return ServiceResult<SubscriptionDto>.NotFound("PLAN_NOT_FOUND", "Plano não encontrado.");
        }

        if (!plan.IsActive)
        {
            return ServiceResult<SubscriptionDto>.BadRequest(
                "INVALID_REQUEST",
                "O plano selecionado está inativo.");
        }

        var netAmountCents = Math.Max(0, plan.AmountCents - request.DiscountCents);
        var firstDueDate = request.FirstDueDate ?? ComputeDefaultFirstDueDate(request.DueDay);

        var subscription = new Subscription
        {
            AcademyId = academyId,
            StudentId = student.Id,
            PlanId = plan.Id,
            PaymentMethod = request.PaymentMethod,
            AmountCents = plan.AmountCents,
            DiscountCents = request.DiscountCents,
            DueDay = request.DueDay,
            FinePercent = plan.FinePercent,
            InterestPercentMonth = plan.InterestPercentMonth,
            Status = SubscriptionStatus.Active
        };

        var initialInvoice = new Invoice
        {
            AcademyId = academyId,
            SubscriptionId = subscription.Id,
            StudentId = student.Id,
            AmountCents = netAmountCents,
            DueDate = firstDueDate,
            Status = netAmountCents == 0 ? InvoiceStatus.Waived : InvoiceStatus.Pending,
            CanceledReason = netAmountCents == 0 ? "Desconto integral (100%)" : null
        };

        if (netAmountCents > 0)
        {
            if (request.PaymentMethod is PaymentMethodPreference.BoletoBolix or PaymentMethodPreference.Pix)
            {
                var chargeResult = await paymentGateway.CreateChargeAsync(
                    new GatewayChargeRequest(
                        AcademyId: academyId,
                        StudentId: student.Id,
                        InvoiceId: initialInvoice.Id,
                        CustomerName: student.FullName,
                        CustomerCpf: student.Cpf,
                        CustomerEmail: student.Email,
                        AmountCents: netAmountCents,
                        DueDate: firstDueDate,
                        PaymentMethod: request.PaymentMethod,
                        FinePercent: plan.FinePercent,
                        InterestPercentMonth: plan.InterestPercentMonth,
                        ExternalCustomerId: student.ExternalCustomerId),
                    ct);

                initialInvoice.ExternalChargeId = chargeResult.ExternalChargeId;
                initialInvoice.BoletoUrl = chargeResult.BoletoUrl;
                initialInvoice.BoletoBarcode = chargeResult.BoletoBarcode;
                initialInvoice.PixCopyPaste = chargeResult.PixCopyPaste;
                if (string.IsNullOrWhiteSpace(student.ExternalCustomerId)
                    && !string.IsNullOrWhiteSpace(chargeResult.ExternalCustomerId))
                {
                    student.ExternalCustomerId = chargeResult.ExternalCustomerId;
                }
            }
            else if (request.PaymentMethod == PaymentMethodPreference.CreditCardRecurring)
            {
                var subResult = await paymentGateway.CreateRecurringCardSubscriptionAsync(
                    new GatewaySubscriptionRequest(
                        AcademyId: academyId,
                        StudentId: student.Id,
                        SubscriptionId: subscription.Id,
                        CustomerName: student.FullName,
                        CustomerCpf: student.Cpf,
                        CustomerEmail: student.Email,
                        AmountCents: netAmountCents,
                        DueDay: request.DueDay,
                        CreditCardToken: request.CreditCardToken,
                        PlanType: plan.PlanType,
                        ExternalCustomerId: student.ExternalCustomerId),
                    ct);

                subscription.ExternalSubscriptionId = subResult.ExternalSubscriptionId;
                initialInvoice.ExternalChargeId = subResult.InitialExternalChargeId;
                if (string.IsNullOrWhiteSpace(student.ExternalCustomerId)
                    && !string.IsNullOrWhiteSpace(subResult.ExternalCustomerId))
                {
                    student.ExternalCustomerId = subResult.ExternalCustomerId;
                }
            }
        }

        subscriptionRepository.Add(subscription);
        invoiceRepository.Add(initialInvoice);
        await unitOfWork.SaveChangesAsync(ct);

        var dto = ToDto(subscription, initialInvoice);
        return ServiceResult<SubscriptionDto>.Created(dto, $"/api/subscriptions/{subscription.Id}");
    }

    public async Task<ServiceResult<IReadOnlyList<SubscriptionDto>>> ListAsync(
        Guid? studentId,
        CancellationToken ct = default)
    {
        if (tenantContext.AcademyId is null)
        {
            return ServiceResult<IReadOnlyList<SubscriptionDto>>.Forbidden();
        }

        var subscriptions = await subscriptionRepository.ListWithDetailsNoTrackingAsync(studentId, ct);
        var result = subscriptions
            .Select(s =>
            {
                var latestInvoice = s.Invoices
                    .OrderByDescending(i => i.CreatedAtUtc)
                    .FirstOrDefault();
                return ToDto(s, latestInvoice);
            })
            .ToList();

        return ServiceResult<IReadOnlyList<SubscriptionDto>>.Ok(result);
    }

    public async Task<ServiceResult<SubscriptionDto>> UpdateAsync(
        Guid id,
        UpdateSubscriptionRequest request,
        CancellationToken ct = default)
    {
        if (tenantContext.AcademyId is not Guid academyId)
        {
            return ServiceResult<SubscriptionDto>.Forbidden();
        }

        if (request is null)
        {
            return ServiceResult<SubscriptionDto>.BadRequest("INVALID_REQUEST", "Dados de atualização inválidos.");
        }

        var subscription = await subscriptionRepository.GetByIdAsync(id, ct);
        if (subscription is null)
        {
            return ServiceResult<SubscriptionDto>.NotFound("SUBSCRIPTION_NOT_FOUND", "Assinatura não encontrada.");
        }

        if (subscription.Status != SubscriptionStatus.Active)
        {
            return ServiceResult<SubscriptionDto>.Conflict(
                "INVALID_SUBSCRIPTION_STATUS",
                "Apenas assinaturas ativas podem ser alteradas.");
        }

        if (request.DueDay.HasValue && request.DueDay.Value is < 1 or > 28)
        {
            return ServiceResult<SubscriptionDto>.BadRequest(
                "INVALID_REQUEST",
                "O dia de vencimento deve estar entre 1 e 28.");
        }

        if (request.DiscountCents.HasValue && request.DiscountCents.Value < 0)
        {
            return ServiceResult<SubscriptionDto>.BadRequest(
                "INVALID_REQUEST",
                "O desconto não pode ser negativo.");
        }

        if (request.PaymentMethod.HasValue && !Enum.IsDefined(request.PaymentMethod.Value))
        {
            return ServiceResult<SubscriptionDto>.BadRequest(
                "INVALID_REQUEST",
                "Forma de pagamento inválida.");
        }

        Plan? newPlan = null;
        if (request.PlanId.HasValue && request.PlanId.Value != subscription.PlanId)
        {
            newPlan = await planRepository.GetByIdNoTrackingAsync(request.PlanId.Value, ct);
            if (newPlan is null)
            {
                return ServiceResult<SubscriptionDto>.NotFound("PLAN_NOT_FOUND", "Plano não encontrado.");
            }

            if (!newPlan.IsActive)
            {
                return ServiceResult<SubscriptionDto>.BadRequest(
                    "INVALID_REQUEST",
                    "O plano selecionado está inativo.");
            }

            subscription.PlanId = newPlan.Id;
            subscription.AmountCents = newPlan.AmountCents;
            subscription.FinePercent = newPlan.FinePercent;
            subscription.InterestPercentMonth = newPlan.InterestPercentMonth;
        }

        if (request.DueDay.HasValue)
        {
            subscription.DueDay = request.DueDay.Value;
        }

        if (request.DiscountCents.HasValue)
        {
            subscription.DiscountCents = request.DiscountCents.Value;
        }

        var targetMethod = request.PaymentMethod ?? subscription.PaymentMethod;
        if (targetMethod == PaymentMethodPreference.CreditCardRecurring
            && subscription.PaymentMethod != PaymentMethodPreference.CreditCardRecurring)
        {
            if (string.IsNullOrWhiteSpace(request.CreditCardToken))
            {
                return ServiceResult<SubscriptionDto>.BadRequest(
                    "INVALID_REQUEST",
                    "Token do cartão de crédito é obrigatório para alterar para cartão recorrente.");
            }

            var student = await studentRepository.GetByIdNoTrackingAsync(subscription.StudentId, ct);
            if (student is null)
            {
                return ServiceResult<SubscriptionDto>.NotFound("STUDENT_NOT_FOUND", "Aluno não encontrado.");
            }

            var planForRecurring = newPlan ?? await planRepository.GetByIdNoTrackingAsync(subscription.PlanId, ct);
            var netAmount = Math.Max(0, subscription.AmountCents - subscription.DiscountCents);
            if (netAmount > 0 && planForRecurring is not null)
            {
                var subResult = await paymentGateway.CreateRecurringCardSubscriptionAsync(
                    new GatewaySubscriptionRequest(
                        AcademyId: academyId,
                        StudentId: student.Id,
                        SubscriptionId: subscription.Id,
                        CustomerName: student.FullName,
                        CustomerCpf: student.Cpf,
                        CustomerEmail: student.Email,
                        AmountCents: netAmount,
                        DueDay: subscription.DueDay,
                        CreditCardToken: request.CreditCardToken,
                        PlanType: planForRecurring.PlanType),
                    ct);
                subscription.ExternalSubscriptionId = subResult.ExternalSubscriptionId;
            }
        }
        else if (targetMethod != PaymentMethodPreference.CreditCardRecurring
                 && !string.IsNullOrWhiteSpace(subscription.ExternalSubscriptionId))
        {
            try
            {
                await paymentGateway.CancelSubscriptionAsync(subscription.ExternalSubscriptionId, ct);
            }
            catch (Exception) when (!ct.IsCancellationRequested)
            {
                // Best-effort cancellation of previous recurring subscription.
            }

            subscription.ExternalSubscriptionId = null;
        }

        subscription.PaymentMethod = targetMethod;
        await unitOfWork.SaveChangesAsync(ct);

        return ServiceResult<SubscriptionDto>.Ok(ToDto(subscription));
    }

    public async Task<ServiceResult<SubscriptionDto>> CancelAsync(
        Guid id,
        CancelSubscriptionRequest? request,
        CancellationToken ct = default)
    {
        if (tenantContext.AcademyId is null)
        {
            return ServiceResult<SubscriptionDto>.Forbidden();
        }

        var subscription = await subscriptionRepository.GetByIdAsync(id, ct);
        if (subscription is null)
        {
            return ServiceResult<SubscriptionDto>.NotFound("SUBSCRIPTION_NOT_FOUND", "Assinatura não encontrada.");
        }

        if (subscription.Status == SubscriptionStatus.Canceled)
        {
            return ServiceResult<SubscriptionDto>.Conflict(
                "INVALID_SUBSCRIPTION_STATUS",
                "Esta assinatura já está cancelada.");
        }

        if (!string.IsNullOrWhiteSpace(subscription.ExternalSubscriptionId))
        {
            try
            {
                await paymentGateway.CancelSubscriptionAsync(subscription.ExternalSubscriptionId, ct);
            }
            catch (Exception) when (!ct.IsCancellationRequested)
            {
                // Best-effort gateway cancellation.
            }
        }

        var reason = string.IsNullOrWhiteSpace(request?.Reason)
            ? "Assinatura cancelada pelo administrador"
            : request.Reason.Trim();
        var cancelOpenInvoices = request?.CancelOpenInvoices ?? true;

        subscription.Status = SubscriptionStatus.Canceled;
        subscription.CanceledAtUtc = DateTime.UtcNow;

        if (cancelOpenInvoices)
        {
            var openInvoices = await invoiceRepository.ListOpenBySubscriptionIdAsync(subscription.Id, ct);
            foreach (var invoice in openInvoices)
            {
                if (!string.IsNullOrWhiteSpace(invoice.ExternalChargeId))
                {
                    try
                    {
                        await paymentGateway.CancelChargeAsync(invoice.ExternalChargeId, ct);
                    }
                    catch (Exception) when (!ct.IsCancellationRequested)
                    {
                        // Best-effort gateway charge cancellation.
                    }
                }

                invoice.Status = InvoiceStatus.Canceled;
                invoice.CanceledReason = reason;
            }
        }

        await unitOfWork.SaveChangesAsync(ct);
        return ServiceResult<SubscriptionDto>.Ok(ToDto(subscription));
    }

    private static DateOnly ComputeDefaultFirstDueDate(int dueDay)
    {
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        if (dueDay >= today.Day)
        {
            return new DateOnly(today.Year, today.Month, dueDay);
        }

        var nextMonth = today.AddMonths(1);
        return new DateOnly(nextMonth.Year, nextMonth.Month, dueDay);
    }

    internal static SubscriptionDto ToDto(Subscription subscription, Invoice? initialInvoice = null) =>
        new(
            subscription.Id,
            subscription.StudentId,
            subscription.PlanId,
            subscription.PaymentMethod,
            subscription.ExternalSubscriptionId,
            subscription.AmountCents,
            subscription.DiscountCents,
            Math.Max(0, subscription.AmountCents - subscription.DiscountCents),
            subscription.DueDay,
            subscription.FinePercent,
            subscription.InterestPercentMonth,
            subscription.Status.ToString(),
            subscription.CreatedAtUtc,
            initialInvoice is null ? null : InvoiceService.ToDto(initialInvoice));
}
