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
                r.BatchId == 7),
            It.Is<GenerationContext>(c =>
                c.Rows.Count == 2 &&
                c.Rows[0].BusinessKey == 101m &&
                c.Rows[1].BusinessKey == 102m &&
                c.Rows[0].AudType == "I" &&
                c.Rows[1].AudType == "I"),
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
    public async Task ExecuteAsync_ChildScenarioAssignsDistinctForeignKeysFromParentKeys()
    {
        var parent = ScenarioMock("Parent", Response("parent.csv", [11m, 12m, 13m]));
        var child = ScenarioMock("Child", Response("child.csv", [101m, 102m, 103m, 104m, 105m, 106m]));

        var allocator = new Mock<IBusinessKeysAllocator>();
        allocator.Setup(x => x.AllocateAsync(3, It.IsAny<CancellationToken>())).ReturnsAsync([11m, 12m, 13m]);
        allocator.Setup(x => x.AllocateAsync(6, It.IsAny<CancellationToken>())).ReturnsAsync([101m, 102m, 103m, 104m, 105m, 106m]);

        var sut = new ScenarioOrchestrator([parent.Object, child.Object], allocator.Object);
        var request = new ScenarioDependencyDto(new ScenarioDependencyNodeDto(
            "Parent",
            3,
            7,
            Children:
            [
                new ScenarioDependencyNodeDto(
                    "Child", 2, 8,
                    ParentKeyProperty: "ParentId",
                    DistinctForeignKeyProperty: "ChildId")
            ]));

        await sut.ExecuteAsync(request, CancellationToken.None);

        child.Verify(x => x.ExecuteAsync(
            It.IsAny<CreateGenerationRequestDto>(),
            It.Is<GenerationContext>(c =>
                c.Rows.Count == 6 &&
                c.Rows[0].ForeignKeys["ParentId"] == 11m && c.Rows[0].ForeignKeys["ChildId"] == 12m &&
                c.Rows[1].ForeignKeys["ParentId"] == 11m && c.Rows[1].ForeignKeys["ChildId"] == 13m &&
                c.Rows[2].ForeignKeys["ParentId"] == 12m && c.Rows[2].ForeignKeys["ChildId"] == 11m &&
                c.Rows[3].ForeignKeys["ParentId"] == 12m && c.Rows[3].ForeignKeys["ChildId"] == 13m &&
                c.Rows[4].ForeignKeys["ParentId"] == 13m && c.Rows[4].ForeignKeys["ChildId"] == 11m &&
                c.Rows[5].ForeignKeys["ParentId"] == 13m && c.Rows[5].ForeignKeys["ChildId"] == 12m),
            CancellationToken.None), Times.Once);
    }

    [Fact]
    public async Task ExecuteAsync_ChildWithDistinctForeignKeyRequiresTwoDistinctParentKeys()
    {
        var parent = ScenarioMock("Parent", Response("parent.csv", [11m]));
        var child = ScenarioMock("Child", Response("child.csv", [101m]));

        var allocator = new Mock<IBusinessKeysAllocator>();
        allocator.Setup(x => x.AllocateAsync(1, It.IsAny<CancellationToken>())).ReturnsAsync([11m]);
        var sut = new ScenarioOrchestrator([parent.Object, child.Object], allocator.Object);
        var request = new ScenarioDependencyDto(new ScenarioDependencyNodeDto(
            "Parent",
            1,
            7,
            Children:
            [
                new ScenarioDependencyNodeDto(
                    "Child", 1, 8,
                    ParentKeyProperty: "ParentId",
                    DistinctForeignKeyProperty: "ChildId")
            ]));

        var exception = await Assert.ThrowsAsync<GenerationValidationException>(() =>
            sut.ExecuteAsync(request, CancellationToken.None));

        Assert.Equal("At least two distinct parent keys are required to populate 'ChildId'.", exception.Message);
        child.Verify(x => x.ExecuteAsync(
            It.IsAny<CreateGenerationRequestDto>(),
            It.IsAny<GenerationContext>(),
            It.IsAny<CancellationToken>()), Times.Never);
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

    [Fact]
    public async Task ExecuteAsync_RootWithUpdateAndDeleteKeys_AppendsThemAfterAllocatedInsertKeys()
    {
        var scenario = ScenarioMock("TestScenario", Response("root.csv", [101m, 102m, 5m, 6m, 7m]));
        var allocator = new Mock<IBusinessKeysAllocator>();
        allocator
            .Setup(x => x.AllocateAsync(2, It.IsAny<CancellationToken>()))
            .ReturnsAsync([101m, 102m]);

        var sut = new ScenarioOrchestrator([scenario.Object], allocator.Object);
        var request = new ScenarioDependencyDto(new ScenarioDependencyNodeDto(
            "TestScenario", 2, 7,
            UpdateBusinessKeys: [5m, 6m],
            DeleteBusinessKeys: [7m]));

        await sut.ExecuteAsync(request, CancellationToken.None);

        allocator.Verify(x => x.AllocateAsync(2, It.IsAny<CancellationToken>()), Times.Once);
        scenario.Verify(x => x.ExecuteAsync(
            It.Is<CreateGenerationRequestDto>(r => r.RowCount == 2 && r.BatchId == 7),
            It.Is<GenerationContext>(c =>
                c.Rows.Select(row => row.BusinessKey).SequenceEqual(new[] { 101m, 102m, 5m, 6m, 7m }) &&
                c.Rows.Select(row => row.AudType).SequenceEqual(new[] { "I", "I", "U", "U", "D" })),
            CancellationToken.None), Times.Once);
    }

    [Fact]
    public async Task ExecuteAsync_UpdateAndDeleteOnly_DoesNotAllocateKeys()
    {
        var scenario = ScenarioMock("TestScenario", Response("root.csv", [5m, 7m]));
        var allocator = new Mock<IBusinessKeysAllocator>();

        var sut = new ScenarioOrchestrator([scenario.Object], allocator.Object);
        var request = new ScenarioDependencyDto(new ScenarioDependencyNodeDto(
            "TestScenario", null, 7,
            UpdateBusinessKeys: [5m],
            DeleteBusinessKeys: [7m]));

        await sut.ExecuteAsync(request, CancellationToken.None);

        allocator.VerifyNoOtherCalls();
        scenario.Verify(x => x.ExecuteAsync(
            It.IsAny<CreateGenerationRequestDto>(),
            It.Is<GenerationContext>(c =>
                c.Rows.Select(row => row.BusinessKey).SequenceEqual(new[] { 5m, 7m }) &&
                c.Rows.Select(row => row.AudType).SequenceEqual(new[] { "U", "D" })),
            CancellationToken.None), Times.Once);
    }

    [Fact]
    public async Task ExecuteAsync_ChildNodes_AreGeneratedForInsertedParentsOnly_AndIgnoreUpdateAndDeleteKeys()
    {
        var parent = ScenarioMock("Parent", Response("parent.csv", [11m, 5m]));
        var child = ScenarioMock("Child", Response("child.csv", [101m, 102m]));

        var allocator = new Mock<IBusinessKeysAllocator>();
        allocator.Setup(x => x.AllocateAsync(1, It.IsAny<CancellationToken>())).ReturnsAsync([11m]);
        allocator.Setup(x => x.AllocateAsync(2, It.IsAny<CancellationToken>())).ReturnsAsync([101m, 102m]);

        var sut = new ScenarioOrchestrator([parent.Object, child.Object], allocator.Object);
        var request = new ScenarioDependencyDto(new ScenarioDependencyNodeDto(
            "Parent", 1, 7,
            UpdateBusinessKeys: [5m],
            Children:
            [
                new ScenarioDependencyNodeDto(
                    "Child", 2, 8,
                    ParentKeyProperty: "ParentId",
                    UpdateBusinessKeys: [99m],
                    DeleteBusinessKeys: [98m])
            ]));

        await sut.ExecuteAsync(request, CancellationToken.None);

        // 1 inserted parent x 2 child rows each; the updated parent (5) is not a parent for new children
        allocator.Verify(x => x.AllocateAsync(1, It.IsAny<CancellationToken>()), Times.Once);
        allocator.Verify(x => x.AllocateAsync(2, It.IsAny<CancellationToken>()), Times.Once);

        parent.Verify(x => x.ExecuteAsync(
            It.IsAny<CreateGenerationRequestDto>(),
            It.Is<GenerationContext>(c =>
                c.Rows.Select(row => row.BusinessKey).SequenceEqual(new[] { 11m, 5m }) &&
                c.Rows.Select(row => row.AudType).SequenceEqual(new[] { "I", "U" })),
            CancellationToken.None), Times.Once);

        child.Verify(x => x.ExecuteAsync(
            It.Is<CreateGenerationRequestDto>(r => r.BatchId == 8 && r.RowCount == 2),
            It.Is<GenerationContext>(c =>
                c.Rows.Count == 2 &&
                c.Rows.Select(row => row.BusinessKey).SequenceEqual(new[] { 101m, 102m }) &&
                c.Rows.All(row => row.AudType == "I") &&
                c.Rows.All(row => row.ForeignKeys["ParentId"] == 11m)),
            CancellationToken.None), Times.Once);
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