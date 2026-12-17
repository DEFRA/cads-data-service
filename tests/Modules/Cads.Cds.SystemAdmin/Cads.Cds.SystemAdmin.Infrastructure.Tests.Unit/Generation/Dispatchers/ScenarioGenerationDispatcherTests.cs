using Cads.Cds.SystemAdmin.Application.Generation.Orchestrators;
using Cads.Cds.SystemAdmin.Application.Generation.Scenarios;
using Cads.Cds.SystemAdmin.Core.DTOs.Generation;
using Cads.Cds.SystemAdmin.Core.Exceptions;
using Cads.Cds.SystemAdmin.Infrastructure.Generation.Dispatchers;
using Moq;

namespace Cads.Cds.SystemAdmin.Infrastructure.Tests.Unit.Generation.Dispatchers;

public class ScenarioGenerationDispatcherTests
{
    [Fact]
    public async Task DispatchAsync_UnknownScenario_ThrowsGenerationValidationException()
    {
        var mockScenarioOrchestrator = new Mock<IScenarioOrchestrator>();
        var dispatcher = new ScenarioGenerationDispatcher([], mockScenarioOrchestrator.Object);
        var request = new CreateGenerationRequestDto { Scenario = "NonExisting", RowCount = 1 };

        var exception = await Assert.ThrowsAsync<GenerationValidationException>(() =>
            dispatcher.DispatchAsync(request, CancellationToken.None));

        Assert.Equal("Unknown scenario 'NonExisting'.", exception.Message);
        mockScenarioOrchestrator.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task DispatchAsync_KnownScenario_ReturnsOrchestratorResult()
    {
        var expected = Response("TestScenario.csv", [1m, 2m]);
        var mockScenario = ScenarioMock("TestScenario");
        var mockScenarioOrchestrator = new Mock<IScenarioOrchestrator>();
        mockScenarioOrchestrator
            .Setup(x => x.ExecuteAsync(It.IsAny<ScenarioDependencyDto>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync([expected]);
        var dispatcher = new ScenarioGenerationDispatcher([mockScenario.Object], mockScenarioOrchestrator.Object);
        var request = new CreateGenerationRequestDto
        {
            Scenario = "TestScenario",
            RowCount = 2,
            BatchId = 5
        };

        var result = await dispatcher.DispatchAsync(request, CancellationToken.None);

        Assert.Same(expected, result);
        mockScenarioOrchestrator.Verify(x => x.ExecuteAsync(
            It.Is<ScenarioDependencyDto>(d =>
                d.Root.Scenario == "TestScenario" &&
                d.Root.RowCount == 2 &&
                d.Root.BatchId == 5),
            CancellationToken.None), Times.Once);
    }

    [Fact]
    public async Task DispatchAsync_KnownScenarioIsCaseInsensitive()
    {
        var mockScenario = ScenarioMock("TestScenario");
        var mockScenarioOrchestrator = new Mock<IScenarioOrchestrator>();
        mockScenarioOrchestrator
            .Setup(x => x.ExecuteAsync(It.IsAny<ScenarioDependencyDto>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync([Response("TestScenario.csv", [1m])]);
        var dispatcher = new ScenarioGenerationDispatcher([mockScenario.Object], mockScenarioOrchestrator.Object);

        await dispatcher.DispatchAsync(
            new CreateGenerationRequestDto { Scenario = "testscenario", RowCount = 1 },
            CancellationToken.None);

        mockScenarioOrchestrator.Verify(x => x.ExecuteAsync(It.IsAny<ScenarioDependencyDto>(), CancellationToken.None), Times.Once);
    }

    [Fact]
    public async Task DispatchBatchAsync_DuplicateScenarioThrowsWithoutDispatchingAgain()
    {
        var mockScenario = ScenarioMock("TestScenario");
        var mockScenarioOrchestrator = new Mock<IScenarioOrchestrator>();
        mockScenarioOrchestrator
            .Setup(x => x.ExecuteAsync(It.IsAny<ScenarioDependencyDto>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync([Response("TestScenario.csv", [1m])]);
        var dispatcher = new ScenarioGenerationDispatcher([mockScenario.Object], mockScenarioOrchestrator.Object);
        var requests = new[]
        {
            new CreateGenerationRequestDto { Scenario = "TestScenario", RowCount = 1 },
            new CreateGenerationRequestDto { Scenario = "testscenario", RowCount = 1 }
        };

        var exception = await Assert.ThrowsAsync<GenerationValidationException>(() =>
            dispatcher.DispatchBatchAsync(requests, CancellationToken.None));

        Assert.Equal("Duplicate scenario 'testscenario' in batch request.", exception.Message);
        mockScenarioOrchestrator.Verify(x => x.ExecuteAsync(It.IsAny<ScenarioDependencyDto>(), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task DispatchBatchAsync_ReturnsResultsByScenarioName()
    {
        var mockScenario = ScenarioMock("TestScenario");
        var mockScenarioOrchestrator = new Mock<IScenarioOrchestrator>();
        mockScenarioOrchestrator
            .Setup(x => x.ExecuteAsync(It.IsAny<ScenarioDependencyDto>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((ScenarioDependencyDto d, CancellationToken _) =>
                [Response($"{d.Root.Scenario}.csv", [d.Root.RowCount.GetValueOrDefault()])]);
        var dispatcher = new ScenarioGenerationDispatcher([mockScenario.Object], mockScenarioOrchestrator.Object);

        var results = await dispatcher.DispatchBatchAsync(
            [new CreateGenerationRequestDto { Scenario = "TestScenario", RowCount = 3 }],
            CancellationToken.None);

        Assert.True(results.ContainsKey("TestScenario"));
        Assert.Equal("TestScenario.csv", results["TestScenario"].FileName);
    }

    [Fact]
    public async Task DispatchAsync_DependencyRequestReturnsAllOrchestratorResults()
    {
        var mockScenario = ScenarioMock("ct_location_bulk_scenario");
        var mockScenarioOrchestrator = new Mock<IScenarioOrchestrator>();
        var expected = new[]
        {
            Response("parent.csv", [1m]),
            Response("child.csv", [11m, 12m])
        };
        mockScenarioOrchestrator
            .Setup(x => x.ExecuteAsync(It.IsAny<ScenarioDependencyDto>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(expected);
        var dispatcher = new ScenarioGenerationDispatcher([mockScenario.Object], mockScenarioOrchestrator.Object);
        var request = new CreateDependencyGenerationRequestDto
        {
            Scenario = "ct_location_bulk_scenario",
            RowCount = 1,
            BatchId = 9
        };

        var response = await dispatcher.DispatchAsync(request, CancellationToken.None);

        Assert.Equal(expected, response.Results);
        mockScenarioOrchestrator.Verify(x => x.ExecuteAsync(
            It.Is<ScenarioDependencyDto>(d =>
                d.Root.Children != null && d.Root.Children.Count == 3 &&
                d.Root.Children[0].ParentKeyProperty == "LidLocId" &&
                d.Root.Children[1].ParentKeyProperty == "LprLocId" &&
                d.Root.Children[2].ParentKeyProperty == "LlrLocIdParent"),
            CancellationToken.None), Times.Once);
    }

    [Fact]
    public async Task DispatchAsync_UpdateAndDeleteKeys_ArePassedToTheRootNode()
    {
        var mockScenario = ScenarioMock("TestScenario");
        var mockScenarioOrchestrator = new Mock<IScenarioOrchestrator>();
        mockScenarioOrchestrator
            .Setup(x => x.ExecuteAsync(It.IsAny<ScenarioDependencyDto>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync([Response("TestScenario.csv", [1m])]);
        var dispatcher = new ScenarioGenerationDispatcher([mockScenario.Object], mockScenarioOrchestrator.Object);

        await dispatcher.DispatchAsync(
            new CreateGenerationRequestDto
            {
                Scenario = "TestScenario",
                RowCount = 2,
                BatchId = 5,
                UpdateBusinessKeys = [10m, 11m],
                DeleteBusinessKeys = [12m]
            },
            CancellationToken.None);

        mockScenarioOrchestrator.Verify(x => x.ExecuteAsync(
            It.Is<ScenarioDependencyDto>(d =>
                d.Root.RowCount == 2 &&
                d.Root.UpdateBusinessKeys != null && d.Root.UpdateBusinessKeys.SequenceEqual(new[] { 10m, 11m }) &&
                d.Root.DeleteBusinessKeys != null && d.Root.DeleteBusinessKeys.SequenceEqual(new[] { 12m })),
            CancellationToken.None), Times.Once);
    }

    [Fact]
    public async Task DispatchAsync_UpdateOnlyRequest_LeavesRowCountNullOnTheRootNode()
    {
        var mockScenario = ScenarioMock("TestScenario");
        var mockScenarioOrchestrator = new Mock<IScenarioOrchestrator>();
        mockScenarioOrchestrator
            .Setup(x => x.ExecuteAsync(It.IsAny<ScenarioDependencyDto>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync([Response("TestScenario.csv", [10m])]);
        var dispatcher = new ScenarioGenerationDispatcher([mockScenario.Object], mockScenarioOrchestrator.Object);

        await dispatcher.DispatchAsync(
            new CreateGenerationRequestDto
            {
                Scenario = "TestScenario",
                BatchId = 5,
                UpdateBusinessKeys = [10m]
            },
            CancellationToken.None);

        mockScenarioOrchestrator.Verify(x => x.ExecuteAsync(
            It.Is<ScenarioDependencyDto>(d =>
                d.Root.RowCount == null &&
                d.Root.UpdateBusinessKeys != null && d.Root.UpdateBusinessKeys.SequenceEqual(new[] { 10m }) &&
                d.Root.DeleteBusinessKeys == null),
            CancellationToken.None), Times.Once);
    }

    private static Mock<IGenerationScenario> ScenarioMock(string name)
    {
        var scenario = new Mock<IGenerationScenario>();
        scenario.SetupGet(x => x.Name).Returns(name);
        return scenario;
    }

    private static CreateGenerationResponseDto Response(string fileName, IEnumerable<decimal> keys) =>
        new()
        {
            FileName = fileName,
            GroupKey = "group",
            Content = "content",
            BusinessKeys = keys
        };
}