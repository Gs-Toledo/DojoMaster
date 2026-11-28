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

    Task<ServiceResult<InvoiceDto>> MarkAsPaidManuallyAsync(
        Guid id,
        ManualPayInvoiceRequest request,
        CancellationToken ct = default);

    Task<ServiceResult<InvoiceDto>> WaiveAsync(
        Guid id,
        WaiveInvoiceRequest request,
        CancellationToken ct = default);
}

public sealed class InvoiceService(
    ITenantContext tenantContext,
    IInvoiceRepository invoiceRepository,
    IPaymentGateway paymentGateway,
    IUnitOfWork unitOfWork) : IInvoiceService
{
    public async Task<ServiceResult<IReadOnlyList<InvoiceDto>>> ListAsync(
        Guid? studentId,
        string? status,
        CancellationToken ct = default)
    {
        if (tenantContext.AcademyId is null)
        {
            return ServiceResult<IReadOnlyList<InvoiceDto>>.Forbidden();
        }

        InvoiceStatus? parsedStatus = null;
        if (!string.IsNullOrWhiteSpace(status))
        {
            var trimmed = status.Trim();
            if (int.TryParse(trimmed, out _)
                || !Enum.TryParse<InvoiceStatus>(trimmed, ignoreCase: true, out var statusValue)
                || !Enum.IsDefined(statusValue))
            {
                return ServiceResult<IReadOnlyList<InvoiceDto>>.BadRequest(
                    "INVALID_REQUEST",
                    "Status de fatura inválido.");
            }

            parsedStatus = statusValue;
        }

        var invoices = await invoiceRepository.ListFilteredNoTrackingAsync(studentId, parsedStatus, ct);
        var result = invoices.Select(ToDto).ToList();
        return ServiceResult<IReadOnlyList<InvoiceDto>>.Ok(result);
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
            invoice.CanceledReason);
}
