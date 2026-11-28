using DojoMaster.Domain.Entities;
using DojoMaster.Domain.Enums;
using DojoMaster.Services.Abstractions;
using DojoMaster.Services.Abstractions.Repositories;
using DojoMaster.Services.Common;
using DojoMaster.Services.DTOs;

namespace DojoMaster.Services.Services;

public interface IDashboardService
{
    Task<ServiceResult<FinancialDashboardDto>> GetFinancialDashboardAsync(
        int? year,
        int? month,
        CancellationToken ct = default);

    Task<ServiceResult<StudentsDashboardDto>> GetStudentsDashboardAsync(
        CancellationToken ct = default);
}

public sealed class DashboardService(
    ITenantContext tenantContext,
    IInvoiceRepository invoiceRepository,
    IStudentRepository studentRepository) : IDashboardService
{
    public async Task<ServiceResult<FinancialDashboardDto>> GetFinancialDashboardAsync(
        int? year,
        int? month,
        CancellationToken ct = default)
    {
        if (tenantContext.AcademyId is null)
        {
            return ServiceResult<FinancialDashboardDto>.Forbidden();
        }

        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var targetYear = year ?? today.Year;
        var targetMonth = month ?? today.Month;

        if (targetYear < 2000 || targetYear > 2100 || targetMonth < 1 || targetMonth > 12)
        {
            return ServiceResult<FinancialDashboardDto>.BadRequest(
                "INVALID_REQUEST",
                "Ano ou mês inválido. Informe um ano entre 2000 e 2100 e um mês entre 1 e 12.");
        }

        var monthStart = new DateOnly(targetYear, targetMonth, 1);
        var monthEnd = new DateOnly(targetYear, targetMonth, DateTime.DaysInMonth(targetYear, targetMonth));

        var monthInvoices = await invoiceRepository.ListByDueDateRangeNoTrackingAsync(
            monthStart,
            monthEnd,
            ct);

        var expectedRevenueCents = monthInvoices
            .Where(i => i.Status is InvoiceStatus.Pending or InvoiceStatus.Paid or InvoiceStatus.Overdue)
            .Sum(i => (long)i.AmountCents);

        var receivedRevenueCents = monthInvoices
            .Where(i => i.Status == InvoiceStatus.Paid)
            .Sum(i => (long)(i.PaidAmountCents ?? i.AmountCents));

        var overdueEntities = await invoiceRepository.ListWithStudentByStatusNoTrackingAsync(
            InvoiceStatus.Overdue,
            ct);

        var overdueAmountCents = overdueEntities.Sum(i => (long)i.AmountCents);
        var overdueStudentsCount = overdueEntities
            .Select(i => i.StudentId)
            .Distinct()
            .Count();

        var upcomingEntities = await invoiceRepository.ListPendingWithStudentByDueDateRangeNoTrackingAsync(
            today,
            today.AddDays(7),
            ct);

        var upcomingItems = upcomingEntities
            .Select(ToInvoiceItemDto)
            .OrderBy(i => i.DueDate)
            .ThenBy(i => i.StudentName, StringComparer.OrdinalIgnoreCase)
            .ThenBy(i => i.InvoiceId)
            .ToList();

        var overdueItems = overdueEntities
            .Select(ToInvoiceItemDto)
            .OrderBy(i => i.DueDate)
            .ThenBy(i => i.StudentName, StringComparer.OrdinalIgnoreCase)
            .ThenBy(i => i.InvoiceId)
            .ToList();

        return ServiceResult<FinancialDashboardDto>.Ok(new FinancialDashboardDto(
            Year: targetYear,
            Month: targetMonth,
            ExpectedRevenueCents: expectedRevenueCents,
            ReceivedRevenueCents: receivedRevenueCents,
            OverdueAmountCents: overdueAmountCents,
            OverdueStudentsCount: overdueStudentsCount,
            UpcomingDueInvoices: upcomingItems,
            OverdueInvoices: overdueItems));
    }

    public async Task<ServiceResult<StudentsDashboardDto>> GetStudentsDashboardAsync(
        CancellationToken ct = default)
    {
        if (tenantContext.AcademyId is null)
        {
            return ServiceResult<StudentsDashboardDto>.Forbidden();
        }

        var students = await studentRepository.ListForDashboardNoTrackingAsync(ct);

        var activeStudentsCount = students.Count(s => s.Status == StudentStatus.Active);
        var pausedStudentsCount = students.Count(s => s.Status == StudentStatus.Paused);
        var inactiveStudentsCount = students.Count(s => s.Status == StudentStatus.Inactive);

        var nonAnonymized = students
            .Where(s => s.Status != StudentStatus.Anonymized)
            .ToList();

        var pendingMedicalCertificateCount = nonAnonymized.Count(s =>
            s.MedicalCertificateStatus is MedicalCertificateStatus.PendingUpload
                or MedicalCertificateStatus.PendingReview
                or MedicalCertificateStatus.Rejected);

        var studentsWithComorbiditiesCount = nonAnonymized.Count(s =>
            s.ComorbidityFlags.Any(c => c.IsActive));

        var byModality = students
            .Where(s => s.Status == StudentStatus.Active)
            .SelectMany(s => s.StudentModalities
                .Where(sm => sm.Modality is not null && !string.IsNullOrWhiteSpace(sm.Modality.Name))
                .Select(sm => new { s.Id, ModalityName = sm.Modality!.Name.Trim() }))
            .GroupBy(x => x.ModalityName, StringComparer.OrdinalIgnoreCase)
            .Select(g => new ModalityCountDto(
                g.First().ModalityName,
                g.Select(x => x.Id).Distinct().Count()))
            .OrderByDescending(m => m.StudentCount)
            .ThenBy(m => m.ModalityName, StringComparer.OrdinalIgnoreCase)
            .ToList();

        return ServiceResult<StudentsDashboardDto>.Ok(new StudentsDashboardDto(
            ActiveStudentsCount: activeStudentsCount,
            PausedStudentsCount: pausedStudentsCount,
            InactiveStudentsCount: inactiveStudentsCount,
            PendingMedicalCertificateCount: pendingMedicalCertificateCount,
            StudentsWithComorbiditiesCount: studentsWithComorbiditiesCount,
            ByModality: byModality));
    }

    private static DashboardInvoiceItemDto ToInvoiceItemDto(Invoice invoice) =>
        new(
            InvoiceId: invoice.Id,
            StudentId: invoice.StudentId,
            StudentName: invoice.Student?.FullName ?? string.Empty,
            AmountCents: invoice.AmountCents,
            DueDate: invoice.DueDate,
            Status: invoice.Status.ToString());
}
