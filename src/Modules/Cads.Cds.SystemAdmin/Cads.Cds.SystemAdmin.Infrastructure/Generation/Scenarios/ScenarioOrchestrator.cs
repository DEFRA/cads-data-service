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
        ExecuteAsync(ScenarioDependencyDto request, CancellationToken ct)
    {
        var results = new List<CreateGenerationResponseDto>();

        await GenerateNodeAsync(
            request.Root,
            parentKeys: [],
            results,
            ct);

        return results;
    }

    private async Task GenerateNodeAsync(
        ScenarioDependencyNodeDto node,
        IReadOnlyList<decimal> parentKeys,
        IList<CreateGenerationResponseDto> results,
        CancellationToken ct)
    {
        var scenario = GetScenario(node.Scenario);

        var rowCount = node.ParentKeyProperty is null
            ? node.RowCount
            : checked(parentKeys.Count * node.RowCount.GetValueOrDefault());

        var keys = node.BusinessKeys;

        if (keys == null)
        {
            keys = await keyAllocator.AllocateAsync(rowCount.GetValueOrDefault(), ct);
        }

        var rows = keys.Select((key, index) =>
        {
            var foreignKeys = new Dictionary<string, decimal>();

            if (node.ParentKeyProperty is { } parentKeyProperty)
            {
                var parentIndex = index / node.RowCount.GetValueOrDefault();
                foreignKeys[parentKeyProperty] = parentKeys[parentIndex];
            }

            return new GenerationRowContext(key, foreignKeys);
        }).ToArray();

        var request = new CreateGenerationRequestDto
        {
            Scenario = node.Scenario,
            BatchId = node.BatchId,
            RowCount = node.RowCount,
            BusinessKeys = keys
        };

        results.Add(
            await scenario.ExecuteAsync(request, new GenerationContext(rows), ct));

        foreach (var child in node.Children ?? [])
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