using Cads.Cds.SystemAdmin.Application.Teardown.Channels;
using Cads.Cds.SystemAdmin.Application.Teardown.Jobs;
using Cads.Cds.SystemAdmin.Application.Teardown.Orchestrators;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using System;
using System.Threading;
using System.Threading.Tasks;

namespace Cads.Cds.SystemAdmin.Infrastructure.Teardown.Services;

public class TeardownJobBackgroundService(
    ITeardownJobQueue queue,
    IServiceScopeFactory scopeFactory,
    ILogger<TeardownJobBackgroundService> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        try
        {
            await foreach (var job in queue.ReadAllAsync(stoppingToken))
            {
                await ProcessJobAsync(job, stoppingToken);
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // Graceful shutdown requested.
        }
    }

    private async Task ProcessJobAsync(TeardownJob job, CancellationToken cancellationToken)
    {
        try
        {
            await using var scope = scopeFactory.CreateAsyncScope();
            var orchestrator = scope.ServiceProvider.GetRequiredService<ITeardownOrchestrator>();
            await orchestrator.ExecuteAsync(job, cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            if (logger.IsEnabled(LogLevel.Warning))
            {
                logger.LogWarning("Teardown for group key {GroupKey} cancelled by host shutdown. Request it again to finish it.", job.GroupKey);
            }
        }
        catch (Exception ex)
        {
            if (logger.IsEnabled(LogLevel.Error))
            {
                logger.LogError(ex, "Teardown failed for group key {GroupKey}", job.GroupKey);
            }
        }
    }
}