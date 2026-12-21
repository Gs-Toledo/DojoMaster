using DojoMaster.Services.Services;
using Microsoft.Extensions.DependencyInjection;

namespace DojoMaster.Services;

public static class DependencyInjection
{
    public static IServiceCollection AddApplicationServices(this IServiceCollection services)
    {
        services.AddScoped<IAcademyService, AcademyService>();
        services.AddScoped<IJwtTokenService, JwtTokenService>();
        services.AddScoped<IAuthService, AuthService>();
        services.AddScoped<IModalityService, ModalityService>();
        services.AddScoped<ITeacherService, TeacherService>();
        services.AddScoped<IEnrollmentService, EnrollmentService>();
        services.AddScoped<IStudentService, StudentService>();
        services.AddScoped<IStudentImportService, StudentImportService>();
        services.AddScoped<IComorbidityService, ComorbidityService>();
        services.AddScoped<IEnrollmentPdfService, EnrollmentPdfService>();
        services.AddScoped<ILgpdService, LgpdService>();
        services.AddScoped<IPlanService, PlanService>();
        services.AddScoped<ISubscriptionService, SubscriptionService>();
        services.AddScoped<IInvoiceService, InvoiceService>();
        services.AddScoped<IPaymentWebhookService, PaymentWebhookService>();
        services.AddScoped<IBillingNotificationService, BillingNotificationService>();
        services.AddScoped<IDashboardService, DashboardService>();
        services.AddScoped<IBootstrapService, BootstrapService>();
        services.AddScoped<IPlatformService, PlatformService>();
        services.AddScoped<IPaymentConfigService, PaymentConfigService>();
        services.AddScoped<IRecurringBillingService, RecurringBillingService>();

        return services;
    }
}
