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
        services.AddScoped<IModalityRepository, ModalityRepository>();
        services.AddScoped<ITeacherRepository, TeacherRepository>();
        services.AddScoped<IStudentRepository, StudentRepository>();
        services.AddScoped<IComorbidityRepository, ComorbidityRepository>();
        services.AddScoped<ILgpdAuditLogRepository, LgpdAuditLogRepository>();
        services.AddScoped<IPlanRepository, PlanRepository>();
        services.AddScoped<ISubscriptionRepository, SubscriptionRepository>();
        services.AddScoped<IInvoiceRepository, InvoiceRepository>();
        services.AddScoped<IWebhookEventRepository, WebhookEventRepository>();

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
        services.AddSingleton<IFileStorage, LocalFileStorage>();
        services.AddSingleton<IEnrollmentPdfGenerator, QuestPdfEnrollmentPdfGenerator>();
        services.AddHostedService<RetentionPurgeWorker>();

        return services;
    }
}
