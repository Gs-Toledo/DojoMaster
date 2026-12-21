using DojoMaster.Domain.Entities;
using DojoMaster.Domain.Enums;
using DojoMaster.Services.Abstractions;
using DojoMaster.Services.Abstractions.Repositories;
using DojoMaster.Services.Common;
using DojoMaster.Services.DTOs;

namespace DojoMaster.Services.Services;

public interface IInvoiceService
{
    Task<ServiceResult<IReadOnlyList<InvoiceDto>>> ListAsync(
        Guid? studentId,
        string? status,
        CancellationToken ct = default);

    Task<ServiceResult<PagedResult<InvoiceDto>>> ListPagedAsync(
        Guid? studentId,
        string? status,
        int? month,
        int? year,
        string? search,
        int? page,
        int? pageSize,
        CancellationToken ct = default);

    Task<ServiceResult<InvoiceDto>> CreateStandaloneAsync(
        CreateStandaloneInvoiceRequest request,
        CancellationToken ct = default);

    Task<ServiceResult<InvoiceDto>> MarkAsPaidManuallyAsync(
        Guid id,
        ManualPayInvoiceRequest request,
        CancellationToken ct = default);

    Task<ServiceResult<InvoiceDto>> WaiveAsync(
        Guid id,
        WaiveInvoiceRequest request,
        CancellationToken ct = default);

    Task<ServiceResult<InvoiceDto>> SyncWithGatewayAsync(
        Guid id,
        CancellationToken ct = default);
}

public sealed class InvoiceService(
    ITenantContext tenantContext,
    IStudentRepository studentRepository,
    IInvoiceRepository invoiceRepository,
    IPaymentGateway paymentGateway,
    IUnitOfWork unitOfWork) : IInvoiceService
{
    public async Task<ServiceResult<IReadOnlyList<InvoiceDto>>> ListAsync(
        Guid? studentId,
        string? status,
        CancellationToken ct = default)
    {
        var paged = await ListPagedAsync(studentId, status, null, null, null, null, null, ct);
        if (!paged.IsSuccess)
        {
            return ServiceResult<IReadOnlyList<InvoiceDto>>.Fail(paged.StatusCode, paged.Error);
        }

        return ServiceResult<IReadOnlyList<InvoiceDto>>.Ok(paged.Value!.Items);
    }

    public async Task<ServiceResult<PagedResult<InvoiceDto>>> ListPagedAsync(
        Guid? studentId,
        string? status,
        int? month,
        int? year,
        string? search,
        int? page,
        int? pageSize,
        CancellationToken ct = default)
    {
        if (tenantContext.AcademyId is null)
        {
            return ServiceResult<PagedResult<InvoiceDto>>.Forbidden();
        }

        if (month.HasValue && month.Value is < 1 or > 12)
        {
            return ServiceResult<PagedResult<InvoiceDto>>.BadRequest("INVALID_REQUEST", "Mês inválido (1 a 12).");
        }

        if (year.HasValue && year.Value is < 2000 or > 2100)
        {
            return ServiceResult<PagedResult<InvoiceDto>>.BadRequest("INVALID_REQUEST", "Ano inválido.");
        }

        if (month.HasValue && !year.HasValue)
        {
            year = DateTime.UtcNow.Year;
        }

        InvoiceStatus? parsedStatus = null;
        if (!string.IsNullOrWhiteSpace(status))
        {
            var trimmed = status.Trim();
            if (int.TryParse(trimmed, out _)
                || !Enum.TryParse<InvoiceStatus>(trimmed, ignoreCase: true, out var statusValue)
                || !Enum.IsDefined(statusValue))
            {
                return ServiceResult<PagedResult<InvoiceDto>>.BadRequest(
                    "INVALID_REQUEST",
                    "Status de fatura inválido.");
            }

            parsedStatus = statusValue;
        }

        var invoices = await invoiceRepository.ListFilteredNoTrackingAsync(studentId, parsedStatus, month, year, search, ct);
        var totalCount = invoices.Count;
        var resolvedPage = Math.Max(1, page ?? 1);
        var resolvedPageSize = pageSize.HasValue ? Math.Clamp(pageSize.Value, 1, 200) : Math.Max(1, totalCount);

        var items = (page.HasValue || pageSize.HasValue
                ? invoices.Skip((resolvedPage - 1) * resolvedPageSize).Take(resolvedPageSize)
                : invoices)
            .Select(ToDto)
            .ToList();

        return ServiceResult<PagedResult<InvoiceDto>>.Ok(
            new PagedResult<InvoiceDto>(items, totalCount, resolvedPage, resolvedPageSize));
    }

    public async Task<ServiceResult<InvoiceDto>> CreateStandaloneAsync(
        CreateStandaloneInvoiceRequest request,
        CancellationToken ct = default)
    {
        if (tenantContext.AcademyId is not Guid academyId)
        {
            return ServiceResult<InvoiceDto>.Forbidden();
        }

        if (request is null
            || request.AmountCents <= 0
            || !Enum.IsDefined(request.PaymentMethod)
            || request.PaymentMethod == PaymentMethodPreference.CreditCardRecurring)
        {
            return ServiceResult<InvoiceDto>.BadRequest(
                "INVALID_REQUEST",
                "Informe um valor positivo e uma forma de pagamento válida para cobrança avulsa.");
        }

        var description = request.Description?.Trim();
        if (string.IsNullOrWhiteSpace(description) || description.Length > 200)
        {
            return ServiceResult<InvoiceDto>.BadRequest(
                "INVALID_REQUEST",
                "Descrição da cobrança avulsa é obrigatória (máximo 200 caracteres).");
        }

        var student = await studentRepository.GetByIdWithDetailsAsync(request.StudentId, ct);
        if (student is null)
        {
            return ServiceResult<InvoiceDto>.NotFound("STUDENT_NOT_FOUND", "Aluno não encontrado.");
        }

        if (student.Status == StudentStatus.Anonymized)
        {
            return ServiceResult<InvoiceDto>.Conflict("ALREADY_ANONYMIZED", "Titular já anonimizado.");
        }

        if (student.Status != StudentStatus.Active)
        {
            return ServiceResult<InvoiceDto>.Conflict(
                "STUDENT_NOT_ACTIVE",
                "Apenas alunos ativos podem receber cobranças avulsas.");
        }

        if (student.IsExempt)
        {
            return ServiceResult<InvoiceDto>.Conflict(
                "STUDENT_IS_EXEMPT",
                "Aluno bolsista/isento não pode receber cobranças.");
        }

        var invoice = new Invoice
        {
            AcademyId = academyId,
            SubscriptionId = null,
            StudentId = student.Id,
            Description = description,
            AmountCents = request.AmountCents,
            DueDate = request.DueDate,
            Status = InvoiceStatus.Pending
        };

        if (request.PaymentMethod is PaymentMethodPreference.Pix or PaymentMethodPreference.BoletoBolix)
        {
            var chargeResult = await paymentGateway.CreateChargeAsync(
                new GatewayChargeRequest(
                    AcademyId: academyId,
                    StudentId: student.Id,
                    InvoiceId: invoice.Id,
                    CustomerName: student.FullName,
                    CustomerCpf: student.Cpf,
                    CustomerEmail: student.Email,
                    AmountCents: request.AmountCents,
                    DueDate: request.DueDate,
                    PaymentMethod: request.PaymentMethod,
                    FinePercent: 0m,
                    InterestPercentMonth: 0m,
                    ExternalCustomerId: student.ExternalCustomerId),
                ct);

            invoice.ExternalChargeId = chargeResult.ExternalChargeId;
            invoice.BoletoUrl = chargeResult.BoletoUrl;
            invoice.BoletoBarcode = chargeResult.BoletoBarcode;
            invoice.PixCopyPaste = chargeResult.PixCopyPaste;
            if (string.IsNullOrWhiteSpace(student.ExternalCustomerId)
                && !string.IsNullOrWhiteSpace(chargeResult.ExternalCustomerId))
            {
                student.ExternalCustomerId = chargeResult.ExternalCustomerId;
            }
        }

        invoiceRepository.Add(invoice);
        await unitOfWork.SaveChangesAsync(ct);

        return ServiceResult<InvoiceDto>.Created(ToDto(invoice), $"/api/invoices/{invoice.Id}");
    }

    public async Task<ServiceResult<InvoiceDto>> MarkAsPaidManuallyAsync(
        Guid id,
        ManualPayInvoiceRequest request,
        CancellationToken ct = default)
    {
        if (tenantContext.AcademyId is null)
        {
            return ServiceResult<InvoiceDto>.Forbidden();
        }

        if (request is null)
        {
            return ServiceResult<InvoiceDto>.BadRequest(
                "INVALID_REQUEST",
                "Forma de pagamento e valor pago válidos são obrigatórios.");
        }

        var trimmedMethod = request.PaymentMethod?.Trim();
        if (string.IsNullOrWhiteSpace(trimmedMethod)
            || trimmedMethod.Length > 64
            || (request.PaidAmountCents.HasValue && request.PaidAmountCents.Value < 0))
        {
            return ServiceResult<InvoiceDto>.BadRequest(
                "INVALID_REQUEST",
                "Forma de pagamento e valor pago válidos são obrigatórios.");
        }

        var invoice = await invoiceRepository.GetByIdAsync(id, ct);
        if (invoice is null)
        {
            return ServiceResult<InvoiceDto>.NotFound("INVOICE_NOT_FOUND", "Fatura não encontrada.");
        }

        if (invoice.Status is not (InvoiceStatus.Pending or InvoiceStatus.Overdue))
        {
            return ServiceResult<InvoiceDto>.Conflict(
                "INVALID_INVOICE_STATUS",
                "Fatura não pode ser marcada como paga neste status.");
        }

        if (!string.IsNullOrWhiteSpace(invoice.ExternalChargeId))
        {
            try
            {
                await paymentGateway.CancelChargeAsync(invoice.ExternalChargeId, ct);
            }
            catch (Exception) when (!ct.IsCancellationRequested)
            {
                // Best-effort gateway cancellation; do not block recording manual payment.
            }
        }

        invoice.Status = InvoiceStatus.Paid;
        invoice.PaidAtUtc = DateTime.UtcNow;
        invoice.PaidAmountCents = request.PaidAmountCents ?? invoice.AmountCents;
        invoice.ManualPaymentMethod = trimmedMethod;

        await unitOfWork.SaveChangesAsync(ct);

        return ServiceResult<InvoiceDto>.Ok(ToDto(invoice));
    }

    public async Task<ServiceResult<InvoiceDto>> WaiveAsync(
        Guid id,
        WaiveInvoiceRequest request,
        CancellationToken ct = default)
    {
        if (tenantContext.AcademyId is null)
        {
            return ServiceResult<InvoiceDto>.Forbidden();
        }

        if (request is null)
        {
            return ServiceResult<InvoiceDto>.BadRequest(
                "INVALID_REQUEST",
                "Motivo da isenção é obrigatório.");
        }

        var trimmedReason = request.Reason?.Trim();
        if (string.IsNullOrWhiteSpace(trimmedReason) || trimmedReason.Length > 300)
        {
            return ServiceResult<InvoiceDto>.BadRequest(
                "INVALID_REQUEST",
                "Motivo da isenção é obrigatório e deve ter no máximo 300 caracteres.");
        }

        var invoice = await invoiceRepository.GetByIdAsync(id, ct);
        if (invoice is null)
        {
            return ServiceResult<InvoiceDto>.NotFound("INVOICE_NOT_FOUND", "Fatura não encontrada.");
        }

        if (invoice.Status is not (InvoiceStatus.Pending or InvoiceStatus.Overdue))
        {
            return ServiceResult<InvoiceDto>.Conflict(
                "INVALID_INVOICE_STATUS",
                "Fatura não pode ser abonada neste status.");
        }

        if (!string.IsNullOrWhiteSpace(invoice.ExternalChargeId))
        {
            await paymentGateway.CancelChargeAsync(invoice.ExternalChargeId, ct);
        }

        invoice.Status = InvoiceStatus.Waived;
        invoice.CanceledReason = trimmedReason;

        await unitOfWork.SaveChangesAsync(ct);

        return ServiceResult<InvoiceDto>.Ok(ToDto(invoice));
    }

    public async Task<ServiceResult<InvoiceDto>> SyncWithGatewayAsync(
        Guid id,
        CancellationToken ct = default)
    {
        if (tenantContext.AcademyId is not Guid academyId)
        {
            return ServiceResult<InvoiceDto>.Forbidden();
        }

        var invoice = await invoiceRepository.GetByIdAsync(id, ct);
        if (invoice is null)
        {
            return ServiceResult<InvoiceDto>.NotFound("INVOICE_NOT_FOUND", "Fatura não encontrada.");
        }

        if (string.IsNullOrWhiteSpace(invoice.ExternalChargeId))
        {
            return ServiceResult<InvoiceDto>.BadRequest(
                "INVOICE_HAS_NO_EXTERNAL_CHARGE",
                "Esta fatura não possui cobrança vinculada no gateway de pagamento.");
        }

        if (invoice.Status is not (InvoiceStatus.Pending or InvoiceStatus.Overdue))
        {
            return ServiceResult<InvoiceDto>.Ok(ToDto(invoice));
        }

        var gatewayStatus = await paymentGateway.GetChargeStatusAsync(academyId, invoice.ExternalChargeId, ct);
        if (gatewayStatus is null)
        {
            return ServiceResult<InvoiceDto>.NotFound(
                "EXTERNAL_CHARGE_NOT_FOUND",
                "Cobrança não encontrada no gateway de pagamento.");
        }

        var normalized = gatewayStatus.Status.Trim().ToUpperInvariant();
        var changed = false;
        switch (normalized)
        {
            case "RECEIVED":
            case "CONFIRMED":
            case "RECEIVED_IN_CASH":
                invoice.Status = InvoiceStatus.Paid;
                invoice.PaidAmountCents = gatewayStatus.PaidAmountCents ?? invoice.AmountCents;
                invoice.PaidAtUtc = gatewayStatus.PaidAtUtc ?? DateTime.UtcNow;
                changed = true;
                break;

            case "OVERDUE":
                if (invoice.Status == InvoiceStatus.Pending)
                {
                    invoice.Status = InvoiceStatus.Overdue;
                    changed = true;
                }
                break;

            case "DELETED":
            case "REFUNDED":
                invoice.Status = InvoiceStatus.Canceled;
                invoice.CanceledReason = $"Sincronização gateway: {normalized}";
                changed = true;
                break;
        }

        if (changed)
        {
            await unitOfWork.SaveChangesAsync(ct);
        }

        return ServiceResult<InvoiceDto>.Ok(ToDto(invoice));
    }

    internal static InvoiceDto ToDto(Invoice invoice) =>
        new(
            invoice.Id,
            invoice.StudentId,
            invoice.SubscriptionId,
            invoice.ExternalChargeId,
            invoice.AmountCents,
            invoice.PaidAmountCents,
            invoice.DueDate,
            invoice.Status.ToString(),
            invoice.BoletoUrl,
            invoice.BoletoBarcode,
            invoice.PixCopyPaste,
            invoice.PaidAtUtc,
            invoice.ManualPaymentMethod,
            invoice.CanceledReason,
            invoice.Description);
}
