using Cads.Cds.SystemAdmin.Application.Imports.Repositories;
using Cads.Cds.SystemAdmin.Application.Teardown.Contexts;
using Cads.Cds.SystemAdmin.Application.Teardown.Jobs;
using Cads.Cds.SystemAdmin.Application.Teardown.Orchestrators;
using Cads.Cds.SystemAdmin.Application.Teardown.Tasks;
using Microsoft.Extensions.Logging;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace Cads.Cds.SystemAdmin.Infrastructure.Teardown.Orchestrators;

public class TeardownOrchestrator(
    ISystemAdminFileImportRepository fileImportRepository,
    IEnumerable<ITeardownTask> teardownTasks,
    ILogger<TeardownOrchestrator> logger) : ITeardownOrchestrator
{
    public async Task ExecuteAsync(TeardownJob job, CancellationToken cancellationToken)
    {
        var tasks = teardownTasks.ToList();

        if (tasks.Count == 0)
        {
            if (logger.IsEnabled(LogLevel.Warning))
            {
                logger.LogWarning("Nothing cleaned up for group key {GroupKey}, no teardown tasks are registered", job.GroupKey);
            }

            return;
        }

        var fileImports = await fileImportRepository.FindAsync(
            x => x.GroupKey == job.GroupKey,
            cancellationToken: cancellationToken);

        var context = new TeardownContext(job.GroupKey, fileImports);

        var results = await Task.WhenAll(tasks.Select(task => RunTaskAsync(task, context, cancellationToken)));

        if (logger.IsEnabled(LogLevel.Information))
        {
            logger.LogInformation(
                "Teardown finished for group key {GroupKey}: {SucceededCount} of {TaskCount} tasks succeeded, {FileCount} files",
                job.GroupKey, results.Count(succeeded => succeeded), tasks.Count, fileImports.Count);
        }
    }

    private async Task<bool> RunTaskAsync(ITeardownTask task, TeardownContext context, CancellationToken cancellationToken)
    {
        try
        {
            await task.ExecuteAsync(context, cancellationToken);
            return true;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            if (logger.IsEnabled(LogLevel.Error))
            {
                logger.LogError(ex, "Teardown task {TaskName} failed for group key {GroupKey}", task.GetType().Name, context.GroupKey);
            }

            return false;
        }
    }
}