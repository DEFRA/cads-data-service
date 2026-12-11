namespace Cads.Cds.SystemAdmin.Core.DTOs.Generation;

public sealed record ScenarioDependencyNodeDto(
    string Scenario,
    int? RowCount,
    int BatchId,
    IEnumerable<decimal>? BusinessKeys = null,
    string? ParentKeyProperty = null,
    IReadOnlyList<ScenarioDependencyNodeDto>? Children = null);

public sealed record ScenarioDependencyDto(
    ScenarioDependencyNodeDto Root);