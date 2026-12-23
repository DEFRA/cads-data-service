using Cads.Cds.SystemAdmin.Application.Teardown.Jobs;
using Cads.Cds.SystemAdmin.Application.Teardown.Orchestrators;
using Cads.Cds.SystemAdmin.Infrastructure.Teardown.Channels;
using Cads.Cds.SystemAdmin.Infrastructure.Teardown.Services;
using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Moq;

namespace Cads.Cds.SystemAdmin.Infrastructure.Tests.Unit.Teardown;

public class TeardownJobBackgroundServiceTests
{
    private static readonly TimeSpan s_timeout = TimeSpan.FromSeconds(5);

    private readonly Mock<ITeardownOrchestrator> _orchestratorMock = new();
    private readonly Mock<ILogger<TeardownJobBackgroundService>> _loggerMock = new();
    private readonly TeardownJobQueue _queue = new();
    private readonly TeardownJobBackgroundService _sut;

    public TeardownJobBackgroundServiceTests()
    {
        _loggerMock.Setup(x => x.IsEnabled(It.IsAny<LogLevel>())).Returns(true);

        var services = new ServiceCollection();
        services.AddScoped(_ => _orchestratorMock.Object);

        _sut = new TeardownJobBackgroundService(
            _queue,
            services.BuildServiceProvider().GetRequiredService<IServiceScopeFactory>(),
            _loggerMock.Object);
    }

    [Fact]
    public async Task GivenQueuedJobs_WhenProcessed_ShouldRunOneAtATimeInOrder()
    {
        var firstStarted = NewSignal();
        var releaseFirst = NewSignal();
        var secondStarted = NewSignal();

        SetupJob("first").Returns(async () =>
        {
            firstStarted.TrySetResult();
            await releaseFirst.Task;
        });
        SetupJob("second").Returns(() =>
        {
            secondStarted.TrySetResult();
            return Task.CompletedTask;
        });

        _queue.TryEnqueue("first");
        _queue.TryEnqueue("second");
        await _sut.StartAsync(TestContext.Current.CancellationToken);

        try
        {
            await firstStarted.Task.WaitAsync(s_timeout, TestContext.Current.CancellationToken);
            await Task.Delay(100, TestContext.Current.CancellationToken);
            secondStarted.Task.IsCompleted.Should().BeFalse();

            releaseFirst.TrySetResult();
            await secondStarted.Task.WaitAsync(s_timeout, TestContext.Current.CancellationToken);
        }
        finally
        {
            releaseFirst.TrySetResult();
            await _sut.StopAsync(CancellationToken.None);
        }
    }

    [Fact]
    public async Task GivenJobFails_WhenProcessed_ShouldLogErrorAndProcessNextJob()
    {
        var secondStarted = NewSignal();
        var failure = new InvalidOperationException("lookup failed");

        SetupJob("first").ThrowsAsync(failure);
        SetupJob("second").Returns(() =>
        {
            secondStarted.TrySetResult();
            return Task.CompletedTask;
        });

        _queue.TryEnqueue("first");
        _queue.TryEnqueue("second");
        await _sut.StartAsync(TestContext.Current.CancellationToken);

        try
        {
            await secondStarted.Task.WaitAsync(s_timeout, TestContext.Current.CancellationToken);
            VerifyLogged(LogLevel.Error, "first", failure);
        }
        finally
        {
            await _sut.StopAsync(CancellationToken.None);
        }
    }

    [Fact]
    public async Task GivenJobRunning_WhenHostStops_ShouldLogWarningAndStopCleanly()
    {
        var started = NewSignal();

        _orchestratorMock
            .Setup(x => x.ExecuteAsync(It.IsAny<TeardownJob>(), It.IsAny<CancellationToken>()))
            .Returns<TeardownJob, CancellationToken>(async (_, cancellationToken) =>
            {
                started.TrySetResult();
                await Task.Delay(Timeout.Infinite, cancellationToken);
            });

        _queue.TryEnqueue("gk");
        await _sut.StartAsync(TestContext.Current.CancellationToken);
        await started.Task.WaitAsync(s_timeout, TestContext.Current.CancellationToken);

        Func<Task> stop = () => _sut.StopAsync(CancellationToken.None);

        await stop.Should().NotThrowAsync();
        VerifyLogged(LogLevel.Warning, "gk", null);
    }

    private static TaskCompletionSource NewSignal() =>
        new(TaskCreationOptions.RunContinuationsAsynchronously);

    private Moq.Language.Flow.ISetup<ITeardownOrchestrator, Task> SetupJob(string groupKey) =>
        _orchestratorMock.Setup(x => x.ExecuteAsync(
            It.Is<TeardownJob>(job => job.GroupKey == groupKey),
            It.IsAny<CancellationToken>()));

    private void VerifyLogged(LogLevel level, string groupKey, Exception? exception) =>
        _loggerMock.Verify(x => x.Log(
            level,
            It.IsAny<EventId>(),
            It.Is<It.IsAnyType>((state, _) => state.ToString()!.Contains(groupKey)),
            exception,
            It.IsAny<Func<It.IsAnyType, Exception?, string>>()), Times.Once);
}