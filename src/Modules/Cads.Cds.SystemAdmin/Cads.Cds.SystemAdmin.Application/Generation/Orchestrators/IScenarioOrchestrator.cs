using Cads.Cds.SystemAdmin.Core.DTOs.Generation;

namespace Cads.Cds.SystemAdmin.Application.Generation.Orchestrators;

public interface IScenarioOrchestrator
{
    Task<IReadOnlyList<CreateGenerationResponseDto>> ExecuteAsync(ScenarioDependencyDto scenarioDependencyDto, CancellationToken ct);
}