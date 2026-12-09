using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Cads.Cds.MiBff.Infrastructure.Reports.Jobs.Services;

public class ReportCleanupBackgroundService(
    ReportCleanupService cleanupService,
    ILogger<ReportCleanupBackgroundService> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromMinutes(1));

        try
        {
            do
            {
                try
                {
                    await cleanupService.RunOnceAsync(stoppingToken);
                }
                catch (Exception ex) when (ex is not OperationCanceledException || !stoppingToken.IsCancellationRequested)
                {
                    logger.LogError(ex, "Failed to poll report jobs for cleanup.");
                }
            } while (await timer.WaitForNextTickAsync(stoppingToken));
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // Expected on host shutdown.
        }
    }
}