using Cads.Cds.SystemAdmin.Application.Generation.Contexts;
using Cads.Cds.SystemAdmin.Application.Generation.Orchestrators;
using Cads.Cds.SystemAdmin.Application.Generation.Scenarios;
using Cads.Cds.SystemAdmin.Application.Generation.Utils;
using Cads.Cds.SystemAdmin.Core.DTOs.Generation;
using Cads.Cds.SystemAdmin.Core.Exceptions;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace Cads.Cds.SystemAdmin.Infrastructure.Generation.Scenarios;

public sealed class ScenarioOrchestrator(
    IEnumerable<IGenerationScenario> scenarios,
    IBusinessKeysAllocator keyAllocator) : IScenarioOrchestrator
{
    private readonly Dictionary<string, IGenerationScenario> _scenarios
        = scenarios.ToDictionary(s => s.Name, StringComparer.OrdinalIgnoreCase);

    public async Task<IReadOnlyList<CreateGenerationResponseDto>>
        ExecuteAsync(ScenarioDependencyDto scenarioDependencyDto, CancellationToken ct)
    {
        var results = new List<CreateGenerationResponseDto>();

        await GenerateNodeAsync(
            scenarioDependencyDto.Root,
            parentKeys: [],
            results,
            ct);

        return results;
    }

    private async Task GenerateNodeAsync(
        ScenarioDependencyNodeDto scenarioDependencyNodeDto,
        IReadOnlyList<decimal> parentKeys,
        IList<CreateGenerationResponseDto> results,
        CancellationToken ct)
    {
        var scenario = GetScenario(scenarioDependencyNodeDto.Scenario);

        var rowCount = scenarioDependencyNodeDto.ParentKeyProperty is null
            ? scenarioDependencyNodeDto.RowCount
            : checked(parentKeys.Count * scenarioDependencyNodeDto.RowCount.GetValueOrDefault());

        var keys = scenarioDependencyNodeDto.BusinessKeys;

        if (keys == null)
        {
            keys = await keyAllocator.AllocateAsync(rowCount.GetValueOrDefault(), ct);
        }

        var rows = keys.Select((key, index) =>
        {
            var foreignKeys = new Dictionary<string, decimal>();

            if (scenarioDependencyNodeDto.ParentKeyProperty is { } parentKeyProperty)
            {
                var parentIndex = index / scenarioDependencyNodeDto.RowCount.GetValueOrDefault();
                foreignKeys[parentKeyProperty] = parentKeys[parentIndex];
            }

            return new GenerationRowContext(key, foreignKeys);
        }).ToArray();

        var request = new CreateGenerationRequestDto
        {
            Scenario = scenarioDependencyNodeDto.Scenario,
            BatchId = scenarioDependencyNodeDto.BatchId,
            RowCount = scenarioDependencyNodeDto.RowCount,
            BusinessKeys = keys
        };

        results.Add(
            await scenario.ExecuteAsync(request, new GenerationContext(rows), ct));

        foreach (var child in scenarioDependencyNodeDto.Children ?? [])
        {
            await GenerateNodeAsync(
                child,
                parentKeys: [.. keys],
                results,
                ct);
        }
    }

    private IGenerationScenario GetScenario(string scenarioName)
    {
        if (!_scenarios.TryGetValue(scenarioName, out var scenario))
        {
            throw new GenerationValidationException($"Unknown scenario '{scenarioName}'.");
        }
        return scenario;
    }
}