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

    /// <summary>
    /// The allocator is no longer called when the row count is zero or null. That matters for update-only or delete-only requests.
    /// </summary>
    /// <param name="scenarioDependencyNodeDto"></param>
    /// <param name="parentKeys"></param>
    /// <param name="results"></param>
    /// <param name="ct"></param>
    /// <returns></returns>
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

        var insertKeys = rowCount > 0
            ? await keyAllocator.AllocateAsync(rowCount.Value, ct)
            : [];

        // Update/delete keys apply to the root file only; children are generated for newly inserted parents.
        var isRoot = scenarioDependencyNodeDto.ParentKeyProperty is null;
        var updateKeys = isRoot ? (scenarioDependencyNodeDto.UpdateBusinessKeys ?? []).ToArray() : [];
        var deleteKeys = isRoot ? (scenarioDependencyNodeDto.DeleteBusinessKeys ?? []).ToArray() : [];

        var rows = new List<GenerationRowContext>();

        for (var index = 0; index < insertKeys.Count; index++)
        {
            var foreignKeys = new Dictionary<string, decimal>();

            if (scenarioDependencyNodeDto.ParentKeyProperty is { } parentKeyProperty)
            {
                var parentIndex = index / scenarioDependencyNodeDto.RowCount.GetValueOrDefault();
                foreignKeys[parentKeyProperty] = parentKeys[parentIndex];
            }

            rows.Add(new GenerationRowContext(insertKeys[index], foreignKeys, "I"));
        }

        rows.AddRange(updateKeys.Select(key => new GenerationRowContext(key, new Dictionary<string, decimal>(), "U")));
        rows.AddRange(deleteKeys.Select(key => new GenerationRowContext(key, new Dictionary<string, decimal>(), "D")));

        var request = new CreateGenerationRequestDto
        {
            Scenario = scenarioDependencyNodeDto.Scenario,
            BatchId = scenarioDependencyNodeDto.BatchId,
            RowCount = scenarioDependencyNodeDto.RowCount
        };

        results.Add(
            await scenario.ExecuteAsync(request, new GenerationContext(rows), ct));

        foreach (var child in scenarioDependencyNodeDto.Children ?? [])
        {
            await GenerateNodeAsync(child, parentKeys: [.. insertKeys], results, ct);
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