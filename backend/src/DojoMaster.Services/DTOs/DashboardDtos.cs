namespace DojoMaster.Services.DTOs;

public sealed record DashboardInvoiceItemDto(
    Guid InvoiceId,
    Guid StudentId,
    string StudentName,
    int AmountCents,
    DateOnly DueDate,
    string Status);

public sealed record FinancialDashboardDto(
    int Year,
    int Month,
    long ExpectedRevenueCents,
    long ReceivedRevenueCents,
    long OverdueAmountCents,
    int OverdueStudentsCount,
    IReadOnlyList<DashboardInvoiceItemDto> UpcomingDueInvoices,
    IReadOnlyList<DashboardInvoiceItemDto> OverdueInvoices);

public sealed record ModalityCountDto(
    string ModalityName,
    int StudentCount);

public sealed record StudentsDashboardDto(
    int ActiveStudentsCount,
    int PausedStudentsCount,
    int InactiveStudentsCount,
    int PendingMedicalCertificateCount,
    int StudentsWithComorbiditiesCount,
    IReadOnlyList<ModalityCountDto> ByModality);
