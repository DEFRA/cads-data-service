using Cads.Cds.BuildingBlocks.Testing.Support.Utilities.Logging;
using Cads.Cds.MiBff.Application.Reports.Storage;
using Cads.Cds.MiBff.Core.Domain.Entities;
using Cads.Cds.MiBff.Core.Domain.Repositories;
using Cads.Cds.MiBff.Infrastructure.Reports.Jobs.Services;
using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Moq;

namespace Cads.Cds.MiBff.Infrastructure.Tests.Unit.Reports.Jobs;

public class ReportCleanupServiceTests
{
    private readonly Mock<IMiReportJobRepository> _repository = new();
    private readonly Mock<IReportFileStore> _fileStore = new();
    private readonly Mock<ICadsMiReportPublisher> _publisher = new();
    private readonly Mock<ILogger<ReportCleanupService>> _logger =
        new Mock<ILogger<ReportCleanupService>>().EnableAllLogLevels();

    private ServiceProvider CreateProvider()
    {
        var services = new ServiceCollection();
        services.AddSingleton(_repository.Object);
        services.AddSingleton(_fileStore.Object);
        services.AddSingleton(_publisher.Object);
        services.AddSingleton(_logger.Object);
        services.AddSingleton<ReportCleanupService>();
        return services.BuildServiceProvider();
    }

    [Fact]
    public async Task RunOnce_WhenExpiredStatusSaveFails_RecordsFailureWithoutRetryingDeletion()
    {
        var job = new MiReportJob { ReportJobId = Guid.NewGuid(), ReportKey = "test", S3Key = "stored-key" };
        _repository.Setup(r => r.ClaimExpiringJobsAsync(50, It.IsAny<CancellationToken>())).ReturnsAsync([job]);
        _repository.Setup(r => r.UpdateStatusAsync(job.ReportJobId, ReportJobStatus.Expired,
                null, null, null, null, null, null, It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("database unavailable"));
        await using var provider = CreateProvider();

        await provider.GetRequiredService<ReportCleanupService>().RunOnceAsync(TestContext.Current.CancellationToken);

        _repository.Verify(r => r.UpdateStatusAsync(job.ReportJobId, ReportJobStatus.Failed,
            null, null, "Report cleanup failed while marking the job expired: database unavailable",
            null, null, null, CancellationToken.None), Times.Once);
        _fileStore.Verify(s => s.DeleteAsync(job.S3Key, It.IsAny<CancellationToken>()), Times.Once);
        _publisher.Verify(p => p.DeleteXlsxAsync(job.ReportKey, job.ReportJobId, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task RunOnce_WhenFailureCannotBeSaved_LogsManualInterventionAndContinues()
    {
        var failed = new MiReportJob { ReportJobId = Guid.NewGuid(), ReportKey = "test", S3Key = "failed-key" };
        var healthy = new MiReportJob { ReportJobId = Guid.NewGuid(), ReportKey = "test", S3Key = "healthy-key" };
        _repository.Setup(r => r.ClaimExpiringJobsAsync(50, It.IsAny<CancellationToken>())).ReturnsAsync([failed, healthy]);
        _fileStore.Setup(s => s.DeleteAsync(failed.S3Key, It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("S3 unavailable"));
        _repository.Setup(r => r.UpdateStatusAsync(failed.ReportJobId, ReportJobStatus.Failed,
                null, null, It.IsAny<string>(), null, null, null, CancellationToken.None))
            .ThrowsAsync(new InvalidOperationException("database unavailable"));
        await using var provider = CreateProvider();

        await provider.GetRequiredService<ReportCleanupService>().RunOnceAsync(TestContext.Current.CancellationToken);

        _repository.Verify(r => r.UpdateStatusAsync(healthy.ReportJobId, ReportJobStatus.Expired,
            null, null, null, null, null, null, It.IsAny<CancellationToken>()), Times.Once);
        _logger.Verify(l => l.Log(LogLevel.Error, It.IsAny<EventId>(),
            It.Is<It.IsAnyType>((state, _) => state.ToString()!.Contains("Manual intervention")
                && state.ToString()!.Contains(failed.ReportJobId.ToString())),
            It.IsAny<Exception>(), It.IsAny<Func<It.IsAnyType, Exception?, string>>()), Times.Once);
    }

    [Fact]
    public async Task RunOnce_WhenAlreadyCancelled_DoesNotClaimJobs()
    {
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        await using var provider = CreateProvider();

        var act = () => provider.GetRequiredService<ReportCleanupService>().RunOnceAsync(cancellation.Token);

        await act.Should().ThrowAsync<OperationCanceledException>();
        _repository.Verify(r => r.ClaimExpiringJobsAsync(It.IsAny<int>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Listener_PollsOnStartAndStopsCleanlyEvenWhenPollingFails(bool fails)
    {
        var polled = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        _repository.Setup(r => r.ClaimExpiringJobsAsync(50, It.IsAny<CancellationToken>()))
            .Returns(() =>
            {
                polled.TrySetResult();
                return fails
                    ? Task.FromException<IReadOnlyList<MiReportJob>>(new InvalidOperationException("database unavailable"))
                    : Task.FromResult<IReadOnlyList<MiReportJob>>([]);
            });
        await using var provider = CreateProvider();
        var logger = new Mock<ILogger<ReportCleanupBackgroundService>>().EnableAllLogLevels();
        using var listener = new ReportCleanupBackgroundService(
            provider.GetRequiredService<ReportCleanupService>(), logger.Object);

        await listener.StartAsync(TestContext.Current.CancellationToken);
        await polled.Task.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
        await listener.StopAsync(TestContext.Current.CancellationToken);

        listener.ExecuteTask!.IsCompletedSuccessfully.Should().BeTrue();
        _repository.Verify(r => r.ClaimExpiringJobsAsync(50, It.IsAny<CancellationToken>()), Times.Once);
        logger.Verify(l => l.Log(LogLevel.Error, It.IsAny<EventId>(), It.IsAny<It.IsAnyType>(),
            It.IsAny<Exception>(), It.IsAny<Func<It.IsAnyType, Exception?, string>>()),
            fails ? Times.Once() : Times.Never());
    }
}