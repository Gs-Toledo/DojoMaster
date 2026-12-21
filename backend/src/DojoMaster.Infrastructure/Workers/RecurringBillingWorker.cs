using DojoMaster.Services.Services;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace DojoMaster.Infrastructure.Workers;

public sealed class RecurringBillingWorker(
    IServiceScopeFactory scopeFactory,
    ILogger<RecurringBillingWorker> logger) : BackgroundService
{
    private static readonly TimeSpan Interval = TimeSpan.FromHours(6);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(Interval);
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                using var scope = scopeFactory.CreateScope();
                var billingService = scope.ServiceProvider.GetRequiredService<IRecurringBillingService>();
                var today = DateOnly.FromDateTime(DateTime.UtcNow);
                var created = await billingService.GenerateUpcomingInvoicesAsync(today, lookaheadDays: 10, stoppingToken);
                if (created > 0)
                {
                    logger.LogInformation("RecurringBillingWorker generated {Count} upcoming invoices.", created);
                }
            }
            catch (Exception ex) when (!stoppingToken.IsCancellationRequested)
            {
                logger.LogError(ex, "RecurringBillingWorker failed during recurring invoice generation.");
            }

            try
            {
                await timer.WaitForNextTickAsync(stoppingToken);
            }
            catch (OperationCanceledException)
            {
                break;
            }
        }
    }
}
