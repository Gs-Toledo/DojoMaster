using DojoMaster.Domain.Entities;
using DojoMaster.Domain.Enums;
using DojoMaster.Services.Abstractions;
using DojoMaster.Services.Abstractions.Repositories;

namespace DojoMaster.Services.Services;

public interface IRecurringBillingService
{
    Task<int> GenerateUpcomingInvoicesAsync(
        DateOnly today,
        int lookaheadDays = 10,
        CancellationToken ct = default);
}

public sealed class RecurringBillingService(
    ISubscriptionRepository subscriptionRepository,
    IInvoiceRepository invoiceRepository,
    IPaymentGateway paymentGateway,
    IUnitOfWork unitOfWork) : IRecurringBillingService
{
    public async Task<int> GenerateUpcomingInvoicesAsync(
        DateOnly today,
        int lookaheadDays = 10,
        CancellationToken ct = default)
    {
        var subscriptions = await subscriptionRepository.ListActiveForRecurringBillingIgnoreFiltersAsync(ct);
        var generated = 0;
        var horizon = today.AddDays(Math.Max(1, lookaheadDays));

        foreach (var sub in subscriptions)
        {
            if (sub.Student is null || sub.Student.IsExempt || sub.Student.Status != StudentStatus.Active)
            {
                continue;
            }

            var targetDueDate = ResolveUpcomingDueDate(today, sub.DueDay);
            if (targetDueDate > horizon)
            {
                continue;
            }

            var exists = await invoiceRepository.ExistsForSubscriptionInMonthIgnoreFiltersAsync(
                sub.Id,
                targetDueDate.Year,
                targetDueDate.Month,
                ct);
            if (exists)
            {
                continue;
            }

            var netAmountCents = Math.Max(0, sub.AmountCents - sub.DiscountCents);
            var invoice = new Invoice
            {
                Id = Guid.NewGuid(),
                AcademyId = sub.AcademyId,
                SubscriptionId = sub.Id,
                StudentId = sub.StudentId,
                AmountCents = netAmountCents,
                DueDate = targetDueDate,
                Status = netAmountCents == 0 ? InvoiceStatus.Waived : InvoiceStatus.Pending,
                Description = $"Mensalidade {targetDueDate:MM/yyyy}",
                CanceledReason = netAmountCents == 0 ? "Desconto integral (100%)" : null
            };

            if (netAmountCents > 0
                && sub.PaymentMethod is PaymentMethodPreference.Pix or PaymentMethodPreference.BoletoBolix)
            {
                var chargeResult = await paymentGateway.CreateChargeAsync(
                    new GatewayChargeRequest(
                        AcademyId: sub.AcademyId,
                        StudentId: sub.StudentId,
                        InvoiceId: invoice.Id,
                        CustomerName: sub.Student.FullName,
                        CustomerCpf: sub.Student.Cpf,
                        CustomerEmail: sub.Student.Email,
                        AmountCents: netAmountCents,
                        DueDate: targetDueDate,
                        PaymentMethod: sub.PaymentMethod,
                        FinePercent: sub.FinePercent,
                        InterestPercentMonth: sub.InterestPercentMonth,
                        ExternalCustomerId: sub.Student.ExternalCustomerId),
                    ct);

                invoice.ExternalChargeId = chargeResult.ExternalChargeId;
                invoice.BoletoUrl = chargeResult.BoletoUrl;
                invoice.BoletoBarcode = chargeResult.BoletoBarcode;
                invoice.PixCopyPaste = chargeResult.PixCopyPaste;

                if (string.IsNullOrWhiteSpace(sub.Student.ExternalCustomerId)
                    && !string.IsNullOrWhiteSpace(chargeResult.ExternalCustomerId))
                {
                    sub.Student.ExternalCustomerId = chargeResult.ExternalCustomerId;
                }
            }

            invoiceRepository.Add(invoice);
            await unitOfWork.SaveChangesAsync(ct);
            generated++;
        }

        return generated;
    }

    private static DateOnly ResolveUpcomingDueDate(DateOnly today, int dueDay)
    {
        var clampedDay = Math.Clamp(dueDay, 1, 28);
        var thisMonth = new DateOnly(today.Year, today.Month, clampedDay);
        if (thisMonth >= today)
        {
            return thisMonth;
        }

        var nextMonth = today.AddMonths(1);
        return new DateOnly(nextMonth.Year, nextMonth.Month, clampedDay);
    }
}
