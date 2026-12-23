using Cads.Cds.BuildingBlocks.Core.Domain.Imports;
using Cads.Cds.SystemAdmin.Application.Imports.Repositories;
using Cads.Cds.SystemAdmin.Application.Teardown.Contexts;
using Cads.Cds.SystemAdmin.Application.Teardown.Jobs;
using Cads.Cds.SystemAdmin.Application.Teardown.Tasks;
using Cads.Cds.SystemAdmin.Infrastructure.Teardown.Orchestrators;
using FluentAssertions;
using Microsoft.Extensions.Logging;
using Moq;
using System.Linq.Expressions;

namespace Cads.Cds.SystemAdmin.Infrastructure.Tests.Unit.Teardown;

public class TeardownOrchestratorTests
{
    private const string GroupKey = "CTSM_CADS_ETE_BULK_10002_CT_LOCATIONS";

    private static readonly TimeSpan s_timeout = TimeSpan.FromSeconds(5);

    private readonly Mock<ISystemAdminFileImportRepository> _repositoryMock = new();
    private readonly Mock<ITeardownTask> _firstTaskMock = new();
    private readonly Mock<ITeardownTask> _secondTaskMock = new();
    private readonly Mock<ILogger<TeardownOrchestrator>> _loggerMock = new();

    private readonly List<FileImport> _fileImports =
    [
        new() { Id = 1, GroupKey = GroupKey, FileName = "PART_001.CSV" },
        new() { Id = 2, GroupKey = "OTHER", FileName = "OTHER_001.CSV" },
        new() { Id = 3, GroupKey = GroupKey, FileName = "PART_002.CSV" }
    ];

    public TeardownOrchestratorTests()
    {
        _loggerMock.Setup(x => x.IsEnabled(It.IsAny<LogLevel>())).Returns(true);

        _repositoryMock
            .Setup(x => x.FindAsync(
                It.IsAny<Expression<Func<FileImport, bool>>>(),
                It.IsAny<Func<IQueryable<FileImport>, IOrderedQueryable<FileImport>>>(),
                It.IsAny<string>(),
                It.IsAny<bool>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync((
                Expression<Func<FileImport, bool>> filter,
                Func<IQueryable<FileImport>, IOrderedQueryable<FileImport>> _,
                string _,
                bool _,
                CancellationToken _) => _fileImports.Where(filter.Compile()).ToList());
    }

    [Fact]
    public async Task GivenTwoTasks_WhenExecuted_ShouldLookUpOnceAndGiveBothTheGroupKeysFiles()
    {
        var contexts = new List<TeardownContext>();
        SetupTask(_firstTaskMock).Callback<TeardownContext, CancellationToken>((context, _) => contexts.Add(context)).Returns(Task.CompletedTask);
        SetupTask(_secondTaskMock).Callback<TeardownContext, CancellationToken>((context, _) => contexts.Add(context)).Returns(Task.CompletedTask);

        await ExecuteAsync(_firstTaskMock.Object, _secondTaskMock.Object);

        contexts.Should().HaveCount(2);
        contexts.Should().OnlyContain(context => context.GroupKey == GroupKey);
        contexts.Should().AllSatisfy(context => context.FileImports.Select(x => x.Id).Should().Equal(1, 3));
        VerifyLookups(Times.Once());
        VerifyLogged(LogLevel.Information, "2 of 2", null);
    }

    [Fact]
    public async Task GivenTwoTasks_WhenExecuted_ShouldRunThemInParallel()
    {
        var firstStarted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var secondStarted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        SetupTask(_firstTaskMock).Returns(async () =>
        {
            firstStarted.TrySetResult();
            await secondStarted.Task.WaitAsync(s_timeout, TestContext.Current.CancellationToken);
        });
        SetupTask(_secondTaskMock).Returns(async () =>
        {
            secondStarted.TrySetResult();
            await firstStarted.Task.WaitAsync(s_timeout, TestContext.Current.CancellationToken);
        });

        await ExecuteAsync(_firstTaskMock.Object, _secondTaskMock.Object);

        VerifyLogged(LogLevel.Information, "2 of 2", null);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task GivenOneTaskFails_WhenExecuted_ShouldLogErrorAndStillRunTheOther(bool firstFails)
    {
        var failure = new InvalidOperationException("delete failed");
        var failing = firstFails ? _firstTaskMock : _secondTaskMock;
        var succeeding = firstFails ? _secondTaskMock : _firstTaskMock;
        SetupTask(failing).Throws(failure);
        SetupTask(succeeding).Returns(Task.CompletedTask);

        await ExecuteAsync(_firstTaskMock.Object, _secondTaskMock.Object);

        succeeding.Verify(x => x.ExecuteAsync(It.IsAny<TeardownContext>(), It.IsAny<CancellationToken>()), Times.Once);
        VerifyLogged(LogLevel.Error, GroupKey, failure);
        VerifyLogged(LogLevel.Information, "1 of 2", null);
    }

    [Fact]
    public async Task GivenBothTasksFail_WhenExecuted_ShouldLogBothErrors()
    {
        var firstFailure = new InvalidOperationException("first");
        var secondFailure = new InvalidOperationException("second");
        SetupTask(_firstTaskMock).ThrowsAsync(firstFailure);
        SetupTask(_secondTaskMock).ThrowsAsync(secondFailure);

        await ExecuteAsync(_firstTaskMock.Object, _secondTaskMock.Object);

        VerifyLogged(LogLevel.Error, GroupKey, firstFailure);
        VerifyLogged(LogLevel.Error, GroupKey, secondFailure);
        VerifyLogged(LogLevel.Information, "0 of 2", null);
    }

    [Fact]
    public async Task GivenNoTasks_WhenExecuted_ShouldLogWarningAndSkipLookup()
    {
        await ExecuteAsync();

        VerifyLogged(LogLevel.Warning, GroupKey, null);
        VerifyLookups(Times.Never());
    }

    [Fact]
    public async Task GivenHostStops_WhenExecuted_ShouldThrowCancellationAndLogNoError()
    {
        using var cancellation = new CancellationTokenSource();
        SetupTask(_firstTaskMock).Returns<TeardownContext, CancellationToken>(async (_, cancellationToken) =>
        {
            await cancellation.CancelAsync();
            cancellationToken.ThrowIfCancellationRequested();
        });
        var sut = CreateSut(_firstTaskMock.Object);

        Func<Task> act = () => sut.ExecuteAsync(new TeardownJob(GroupKey), cancellation.Token);

        await act.Should().ThrowAsync<OperationCanceledException>();
        _loggerMock.Verify(x => x.Log(
            LogLevel.Error,
            It.IsAny<EventId>(),
            It.IsAny<It.IsAnyType>(),
            It.IsAny<Exception?>(),
            It.IsAny<Func<It.IsAnyType, Exception?, string>>()), Times.Never);
    }

    private TeardownOrchestrator CreateSut(params ITeardownTask[] tasks) =>
        new(_repositoryMock.Object, tasks, _loggerMock.Object);

    private Task ExecuteAsync(params ITeardownTask[] tasks) =>
        CreateSut(tasks).ExecuteAsync(new TeardownJob(GroupKey), TestContext.Current.CancellationToken);

    private static Moq.Language.Flow.ISetup<ITeardownTask, Task> SetupTask(Mock<ITeardownTask> taskMock) =>
        taskMock.Setup(x => x.ExecuteAsync(It.IsAny<TeardownContext>(), It.IsAny<CancellationToken>()));

    private void VerifyLookups(Times times) =>
        _repositoryMock.Verify(x => x.FindAsync(
            It.IsAny<Expression<Func<FileImport, bool>>>(),
            It.IsAny<Func<IQueryable<FileImport>, IOrderedQueryable<FileImport>>>(),
            It.IsAny<string>(),
            It.IsAny<bool>(),
            It.IsAny<CancellationToken>()), times);

    private void VerifyLogged(LogLevel level, string text, Exception? exception) =>
        _loggerMock.Verify(x => x.Log(
            level,
            It.IsAny<EventId>(),
            It.Is<It.IsAnyType>((state, _) => state.ToString()!.Contains(text)),
            exception,
            It.IsAny<Func<It.IsAnyType, Exception?, string>>()), Times.Once);
}