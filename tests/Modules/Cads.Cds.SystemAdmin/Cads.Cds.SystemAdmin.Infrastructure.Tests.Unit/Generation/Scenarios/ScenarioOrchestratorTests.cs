using Cads.Cds.SystemAdmin.Application.Generation.Contexts;
using Cads.Cds.SystemAdmin.Application.Generation.Scenarios;
using Cads.Cds.SystemAdmin.Application.Generation.Utils;
using Cads.Cds.SystemAdmin.Core.DTOs.Generation;
using Cads.Cds.SystemAdmin.Core.Exceptions;
using Cads.Cds.SystemAdmin.Infrastructure.Generation.Scenarios;
using Moq;

namespace Cads.Cds.SystemAdmin.Infrastructure.Tests.Unit.Generation.Scenarios;

public class ScenarioOrchestratorTests
{
    [Fact]
    public async Task ExecuteAsync_RootScenarioAllocatesKeysAndExecutesScenario()
    {
        var expected = Response("root.csv", [101m, 102m]);
        var scenario = ScenarioMock("TestScenario", expected);
        var allocator = new Mock<IBusinessKeysAllocator>();
        allocator
            .Setup(x => x.AllocateAsync(2, It.IsAny<CancellationToken>()))
            .ReturnsAsync([101m, 102m]);

        var sut = new ScenarioOrchestrator([scenario.Object], allocator.Object);
        var request = new ScenarioDependencyDto(new ScenarioDependencyNodeDto("TestScenario", 2, 7));

        var results = await sut.ExecuteAsync(request, CancellationToken.None);

        Assert.Single(results);
        Assert.Same(expected, results[0]);
        scenario.Verify(x => x.ExecuteAsync(
            It.Is<CreateGenerationRequestDto>(r =>
                r.Scenario == "TestScenario" &&
                r.RowCount == 2 &&
                r.BatchId == 7 &&
                r.BusinessKeys != null && r.BusinessKeys.SequenceEqual(new decimal[] { 101m, 102m })),
            It.Is<GenerationContext>(c =>
                c.Rows.Count == 2 &&
                c.Rows[0].BusinessKey == 101m &&
                c.Rows[1].BusinessKey == 102m),
            CancellationToken.None), Times.Once);
    }

    [Fact]
    public async Task ExecuteAsync_ScenarioNameIsCaseInsensitive()
    {
        var scenario = ScenarioMock("TestScenario", Response("root.csv", [1m]));
        var allocator = new Mock<IBusinessKeysAllocator>();
        allocator.Setup(x => x.AllocateAsync(1, It.IsAny<CancellationToken>())).ReturnsAsync([1m]);
        var sut = new ScenarioOrchestrator([scenario.Object], allocator.Object);
        var request = new ScenarioDependencyDto(new ScenarioDependencyNodeDto("testscenario", 1, 1));

        await sut.ExecuteAsync(request, CancellationToken.None);

        scenario.Verify(x => x.ExecuteAsync(
            It.Is<CreateGenerationRequestDto>(r => r.Scenario == "testscenario"),
            It.IsAny<GenerationContext>(), CancellationToken.None), Times.Once);
    }

    [Fact]
    public async Task ExecuteAsync_UnknownScenarioThrowsGenerationValidationException()
    {
        var allocator = new Mock<IBusinessKeysAllocator>();
        var sut = new ScenarioOrchestrator([], allocator.Object);
        var request = new ScenarioDependencyDto(new ScenarioDependencyNodeDto("Missing", 1, 1));

        var exception = await Assert.ThrowsAsync<GenerationValidationException>(() =>
            sut.ExecuteAsync(request, CancellationToken.None));

        Assert.Equal("Unknown scenario 'Missing'.", exception.Message);
        allocator.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task ExecuteAsync_ChildScenarioAllocatesByParentKeysAndAddsForeignKeys()
    {
        var parent = ScenarioMock("Parent", Response("parent.csv", [11m, 12m]));
        var child = ScenarioMock("Child", Response("child.csv", [101m, 102m, 103m, 104m]));

        var allocator = new Mock<IBusinessKeysAllocator>();
        allocator.Setup(x => x.AllocateAsync(2, It.IsAny<CancellationToken>())).ReturnsAsync([11m, 12m]);
        allocator.Setup(x => x.AllocateAsync(4, It.IsAny<CancellationToken>())).ReturnsAsync([101m, 102m, 103m, 104m]);

        var sut = new ScenarioOrchestrator([parent.Object, child.Object], allocator.Object);
        var request = new ScenarioDependencyDto(new ScenarioDependencyNodeDto(
            "Parent",
            2,
            7,
            Children:
            [
                new ScenarioDependencyNodeDto("Child", 2, 8, ParentKeyProperty: "ParentId")
            ]));

        var results = await sut.ExecuteAsync(request, CancellationToken.None);

        Assert.Equal(2, results.Count);
        allocator.Verify(x => x.AllocateAsync(2, It.IsAny<CancellationToken>()), Times.Once);
        allocator.Verify(x => x.AllocateAsync(4, It.IsAny<CancellationToken>()), Times.Once);
        child.Verify(x => x.ExecuteAsync(
            It.Is<CreateGenerationRequestDto>(r => r.BatchId == 8 && r.RowCount == 2),
            It.Is<GenerationContext>(c =>
                c.Rows.Count == 4 &&
                c.Rows[0].ForeignKeys["ParentId"] == 11m &&
                c.Rows[1].ForeignKeys["ParentId"] == 11m &&
                c.Rows[2].ForeignKeys["ParentId"] == 12m &&
                c.Rows[3].ForeignKeys["ParentId"] == 12m),
            CancellationToken.None), Times.Once);
    }

    [Fact]
    public async Task ExecuteAsync_PassesCancellationTokenToAllocatorAndScenario()
    {
        using var cts = new CancellationTokenSource();
        var scenario = ScenarioMock("TestScenario", Response("root.csv", [1m]));
        var allocator = new Mock<IBusinessKeysAllocator>();
        allocator.Setup(x => x.AllocateAsync(1, cts.Token)).ReturnsAsync([1m]);
        var sut = new ScenarioOrchestrator([scenario.Object], allocator.Object);

        await sut.ExecuteAsync(
            new ScenarioDependencyDto(new ScenarioDependencyNodeDto("TestScenario", 1, 1)),
            cts.Token);

        allocator.Verify(x => x.AllocateAsync(1, cts.Token), Times.Once);
        scenario.Verify(x => x.ExecuteAsync(
            It.IsAny<CreateGenerationRequestDto>(), It.IsAny<GenerationContext>(), cts.Token), Times.Once);
    }

    private static Mock<IGenerationScenario> ScenarioMock(string name, CreateGenerationResponseDto response)
    {
        var scenario = new Mock<IGenerationScenario>();
        scenario.SetupGet(x => x.Name).Returns(name);
        scenario
            .Setup(x => x.ExecuteAsync(
                It.IsAny<CreateGenerationRequestDto>(),
                It.IsAny<GenerationContext>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(response);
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