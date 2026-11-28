using System.Globalization;
using DojoMaster.Services.Services;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace DojoMaster.Infrastructure.Workers;

public sealed class BillingNotificationWorker : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<BillingNotificationWorker> _logger;
    private readonly TimeSpan _interval;

    public BillingNotificationWorker(
        IServiceScopeFactory scopeFactory,
        ILogger<BillingNotificationWorker> logger,
        IConfiguration configuration)
    {
        _scopeFactory = scopeFactory;
        _logger = logger;

        var rawMinutes = configuration["WhatsApp:NotificationWorkerIntervalMinutes"];
        _interval = double.TryParse(rawMinutes, NumberStyles.Float, CultureInfo.InvariantCulture, out var parsedMinutes) && parsedMinutes > 0
            ? TimeSpan.FromMinutes(parsedMinutes)
            : TimeSpan.FromMinutes(60);
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(_interval);

        try
        {
            while (await timer.WaitForNextTickAsync(stoppingToken))
            {
                await RunOnceAsync(stoppingToken);
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // Graceful shutdown
        }
    }

    private async Task RunOnceAsync(CancellationToken ct)
    {
        try
        {
            using var scope = _scopeFactory.CreateScope();
            var notificationService = scope.ServiceProvider.GetRequiredService<IBillingNotificationService>();
            var sentCount = await notificationService.ProcessDueNotificationsAsync(
                DateOnly.FromDateTime(DateTime.UtcNow),
                ct);

            if (sentCount > 0)
            {
                _logger.LogInformation(
                    "Billing notification worker dispatched {SentCount} WhatsApp reminder(s).",
                    sentCount);
            }
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogError(ex, "Error while running billing notification worker.");
        }
    }
}
