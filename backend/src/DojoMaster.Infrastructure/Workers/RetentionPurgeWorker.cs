using System.Globalization;
using DojoMaster.Services.Services;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace DojoMaster.Infrastructure.Workers;

public sealed class RetentionPurgeWorker : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<RetentionPurgeWorker> _logger;
    private readonly TimeSpan _interval;

    public RetentionPurgeWorker(
        IServiceScopeFactory scopeFactory,
        ILogger<RetentionPurgeWorker> logger,
        IConfiguration configuration)
    {
        _scopeFactory = scopeFactory;
        _logger = logger;

        var rawHours = configuration["Lgpd:RetentionPurgeIntervalHours"];
        _interval = double.TryParse(rawHours, NumberStyles.Float, CultureInfo.InvariantCulture, out var parsedHours) && parsedHours > 0
            ? TimeSpan.FromHours(parsedHours)
            : TimeSpan.FromHours(24);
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
            var lgpdService = scope.ServiceProvider.GetRequiredService<ILgpdService>();
            var purgedCount = await lgpdService.RunRetentionPurgeAsync(DateTime.UtcNow, ct);

            if (purgedCount > 0)
            {
                _logger.LogInformation(
                    "LGPD retention purge completed. Anonymized {PurgedCount} expired inactive student(s).",
                    purgedCount);
            }
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogError(ex, "Error while running LGPD retention purge worker.");
        }
    }
}
