using Cads.Cds.SystemAdmin.Application.Generation.Contexts;
using Cads.Cds.SystemAdmin.Application.Generation.Orchestrators;
using Cads.Cds.SystemAdmin.Application.Generation.Scenarios;
using Cads.Cds.SystemAdmin.Core.DTOs.Generation;
using Cads.Cds.SystemAdmin.Core.Exceptions;
using Cads.Cds.SystemAdmin.Infrastructure.Generation.Dispatchers;
using Moq;

namespace Cads.Cds.SystemAdmin.Infrastructure.Tests.Unit.Dispatchers;

public class ScenarioGenerationDispatcherTests
{
    [Fact]
    public async Task DispatchAsync_UnknownScenario_ThrowsGenerationValidationException()
    {
        // Arrange
        var mockScenarioOrchestrator = new Mock<IScenarioOrchestrator>();
        var dispatcher = new ScenarioGenerationDispatcher([], mockScenarioOrchestrator.Object);
        var request = new CreateGenerationRequestDto { Scenario = "NonExisting", RowCount = 1 };

        // Act & Assert
        await Assert.ThrowsAsync<GenerationValidationException>(() =>
            dispatcher.DispatchAsync(request, CancellationToken.None));
    }

    [Fact]
    public async Task DispatchAsync_KnownScenario_InvokesScenarioExecuteAndReturnsResult()
    {
        // Arrange
        var expected = new CreateGenerationResponseDto
        {
            FileName = "CTSM_CADS_PROD_BULK_00003_004_CT_ANIMAL_STATUSES_2026-08-23-092214.CSV",
            GroupKey = "CTSM_CADS_PROD_BULK_00003_CT_ANIMAL_STATUSES",
            Content = "content",
            BusinessKeys = [1m, 2m]
        };
        var mockScenario = new Mock<IGenerationScenario>();
        mockScenario.SetupGet(s => s.Name).Returns("TestScenario");
        mockScenario
            .Setup(s => s.ExecuteAsync(It.IsAny<CreateGenerationRequestDto>(), It.IsAny<GenerationContext>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(expected)
            .Verifiable();

        var mockScenarioOrchestrator = new Mock<IScenarioOrchestrator>();
        var dispatcher = new ScenarioGenerationDispatcher([mockScenario.Object], mockScenarioOrchestrator.Object);
        var request = new CreateGenerationRequestDto { Scenario = "TestScenario", RowCount = 10 };

        // Act
        var result = await dispatcher.DispatchAsync(request, CancellationToken.None);

        // Assert
        Assert.Equal(expected, result);
        mockScenario.Verify(s => s.ExecuteAsync(request, GenerationContext.Empty, CancellationToken.None), Times.Once);
    }
}