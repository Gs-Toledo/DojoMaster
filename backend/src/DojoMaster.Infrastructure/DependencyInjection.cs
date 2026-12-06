using DojoMaster.Infrastructure.Email;
using DojoMaster.Infrastructure.Excel;
using DojoMaster.Infrastructure.Gateways;
using DojoMaster.Infrastructure.Pdf;
using DojoMaster.Infrastructure.Persistence;
using DojoMaster.Infrastructure.Persistence.Repositories;
using DojoMaster.Infrastructure.Storage;
using DojoMaster.Infrastructure.Workers;
using DojoMaster.Services.Abstractions;
using DojoMaster.Services.Abstractions.Repositories;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using QuestPDF.Infrastructure;

namespace DojoMaster.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        QuestPDF.Settings.License = LicenseType.Community;

        services.AddDbContext<AppDbContext>(options =>
            options.UseNpgsql(
                configuration.GetConnectionString("DefaultConnection"),
                npgsqlOptions => npgsqlOptions.MigrationsAssembly(typeof(AppDbContext).Assembly.FullName)));

        services.AddScoped<IUnitOfWork, UnitOfWork>();

        services.AddScoped<IAcademyRepository, AcademyRepository>();
        services.AddScoped<IUserRepository, UserRepository>();
        services.AddScoped<IRefreshTokenRepository, RefreshTokenRepository>();
        services.AddScoped<IPasswordResetTokenRepository, PasswordResetTokenRepository>();
        services.AddScoped<IModalityRepository, ModalityRepository>();
        services.AddScoped<ITeacherRepository, TeacherRepository>();
        services.AddScoped<IStudentRepository, StudentRepository>();
        services.AddScoped<IComorbidityRepository, ComorbidityRepository>();
        services.AddScoped<ILgpdAuditLogRepository, LgpdAuditLogRepository>();
        services.AddScoped<IPlanRepository, PlanRepository>();
        services.AddScoped<ISubscriptionRepository, SubscriptionRepository>();
        services.AddScoped<IInvoiceRepository, InvoiceRepository>();
        services.AddScoped<IWebhookEventRepository, WebhookEventRepository>();
        services.AddScoped<INotificationRuleRepository, NotificationRuleRepository>();
        services.AddScoped<INotificationLogRepository, NotificationLogRepository>();

        services.Configure<AsaasOptions>(configuration.GetSection(AsaasOptions.SectionName));
        services.AddHttpClient<AsaasPaymentGateway>();
        services.AddSingleton<FakePaymentGateway>();

        var asaasApiKey = configuration["Asaas:ApiKey"];
        if (!string.IsNullOrWhiteSpace(asaasApiKey))
        {
            services.AddScoped<IPaymentGateway>(sp => sp.GetRequiredService<AsaasPaymentGateway>());
        }
        else
        {
            services.AddSingleton<IPaymentGateway>(sp => sp.GetRequiredService<FakePaymentGateway>());
        }

        services.Configure<WhatsAppOptions>(configuration.GetSection(WhatsAppOptions.SectionName));
        services.AddHttpClient<MetaWhatsAppClient>();
        services.AddSingleton<FakeWhatsAppClient>();

        var whatsAppToken = configuration["WhatsApp:AccessToken"];
        if (!string.IsNullOrWhiteSpace(whatsAppToken))
        {
            services.AddScoped<IWhatsAppClient>(sp => sp.GetRequiredService<MetaWhatsAppClient>());
        }
        else
        {
            services.AddSingleton<IWhatsAppClient>(sp => sp.GetRequiredService<FakeWhatsAppClient>());
        }

        services.Configure<EmailOptions>(configuration.GetSection(EmailOptions.SectionName));
        services.AddHttpClient<ResendEmailSender>();
        services.AddSingleton<FakeEmailSender>();
        services.AddScoped<SmtpEmailSender>();

        var emailProvider = configuration["Email:Provider"] ?? "Fake";
        if (string.Equals(emailProvider, "Resend", StringComparison.OrdinalIgnoreCase))
        {
            services.AddScoped<IEmailSender>(sp => sp.GetRequiredService<ResendEmailSender>());
        }
        else if (string.Equals(emailProvider, "Smtp", StringComparison.OrdinalIgnoreCase))
        {
            services.AddScoped<IEmailSender>(sp => sp.GetRequiredService<SmtpEmailSender>());
        }
        else
        {
            services.AddSingleton<IEmailSender>(sp => sp.GetRequiredService<FakeEmailSender>());
        }

        services.Configure<S3StorageOptions>(configuration.GetSection(S3StorageOptions.SectionName));
        services.AddHttpClient<S3CompatibleFileStorage>();
        services.AddSingleton<LocalFileStorage>();

        var storageProvider = configuration["Storage:Provider"] ?? "Local";
        if (string.Equals(storageProvider, "S3", StringComparison.OrdinalIgnoreCase))
        {
            services.AddScoped<IFileStorage>(sp => sp.GetRequiredService<S3CompatibleFileStorage>());
        }
        else
        {
            services.AddSingleton<IFileStorage>(sp => sp.GetRequiredService<LocalFileStorage>());
        }

        services.AddSingleton<IEnrollmentPdfGenerator, QuestPdfEnrollmentPdfGenerator>();
        services.AddSingleton<IExcelWorkbookService, MinimalXlsxWorkbookService>();
        services.AddHostedService<RetentionPurgeWorker>();
        services.AddHostedService<BillingNotificationWorker>();

        return services;
    }
}
