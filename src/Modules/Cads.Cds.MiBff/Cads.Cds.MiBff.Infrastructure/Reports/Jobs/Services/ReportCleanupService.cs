using Cads.Cds.MiBff.Application.Reports.Jobs;
using Cads.Cds.MiBff.Application.Reports.Storage;
using Cads.Cds.MiBff.Core.Domain.Entities;
using Cads.Cds.MiBff.Core.Domain.Repositories;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Cads.Cds.MiBff.Infrastructure.Reports.Jobs.Services;

public class ReportCleanupService(
    IServiceScopeFactory scopeFactory,
    ILogger<ReportCleanupService> logger)
{
    private const int BatchSize = 50;

    public async Task RunOnceAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        IReadOnlyList<MiReportJob> jobs;
        await using (var scope = scopeFactory.CreateAsyncScope())
        {
            var repository = scope.ServiceProvider.GetRequiredService<IMiReportJobRepository>();
            jobs = await repository.ClaimExpiringJobsAsync(BatchSize, cancellationToken);
        }

        foreach (var job in jobs)
        {
            await CleanupAsync(job, cancellationToken);
        }
    }

    private static async Task DeleteInternalQueryData(IServiceProvider services, MiReportJob job,
        CancellationToken cancellationToken)
    {
        var fileStore = services.GetRequiredService<IReportFileStore>();
        var key = job.S3Key;
        if (key is null)
        {
            var reportJobQueryBuilder = services.GetRequiredService<IReportJobQueryBuilder>();
            var reportJobType = reportJobQueryBuilder.Build(job).GetType();
            key = ReportStorageKeys.For(reportJobType, job.ReportJobId);
        }
        await fileStore.DeleteAsync(key, cancellationToken);
    }

    private static async Task DeleteExternalXlsx(IServiceProvider services, MiReportJob job,
        CancellationToken cancellationToken)
    {
        var publisher = services.GetRequiredService<ICadsMiReportPublisher>();
        await publisher.DeleteXlsxAsync(job.ReportKey, job.ReportJobId, cancellationToken);
    }

    private static async Task MarkJobAsExpired(IServiceProvider services, MiReportJob job,
        CancellationToken cancellationToken)
    {
        var repository = services.GetRequiredService<IMiReportJobRepository>();
        await repository.UpdateStatusAsync(
            job.ReportJobId, ReportJobStatus.Expired, cancellationToken: cancellationToken);
    }

    private async Task CleanupAsync(MiReportJob job, CancellationToken cancellationToken)
    {
        var stage = "preparing cleanup";
        try
        {
            await using var scope = scopeFactory.CreateAsyncScope();
            var services = scope.ServiceProvider;

            stage = "deleting internal query data";
            await DeleteInternalQueryData(services, job, cancellationToken);

            stage = "deleting external XLSX";
            await DeleteExternalXlsx(services, job, cancellationToken);

            stage = "marking the job expired";
            await MarkJobAsExpired(services, job, cancellationToken);

            if (logger.IsEnabled(LogLevel.Information))
            {
                logger.LogInformation("Report job {ReportJobId} expired.", job.ReportJobId);
            }
        }
        catch (Exception ex)
        {
            var error = $"Report cleanup failed while {stage}: {ex.Message}";
            if (logger.IsEnabled(LogLevel.Error))
            {
                logger.LogError(ex, "Report job {ReportJobId}: {CleanupError}", job.ReportJobId, error);
            }

            try
            {
                // Use a fresh scope and token: a failed save or shutdown must not prevent
                // recording failure, including for the remaining jobs already claimed.
                await using var scope = scopeFactory.CreateAsyncScope();
                var repository = scope.ServiceProvider.GetRequiredService<IMiReportJobRepository>();
                await repository.UpdateStatusAsync(
                    job.ReportJobId, ReportJobStatus.Failed, error: error, cancellationToken: CancellationToken.None);
            }
            catch (Exception statusException)
            {
                if (logger.IsEnabled(LogLevel.Error))
                {
                    logger.LogError(statusException,
                        "Could not mark report job {ReportJobId} failed after cleanup failure. Manual intervention is required.",
                        job.ReportJobId);
                }
            }
        }
    }
}