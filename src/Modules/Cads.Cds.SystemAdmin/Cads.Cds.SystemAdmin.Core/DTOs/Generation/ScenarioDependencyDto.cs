namespace Cads.Cds.SystemAdmin.Core.DTOs.Generation;

public sealed record ScenarioDependencyNodeDto(
    string Scenario,
    int RowCount,
    int BatchId,
    string? ParentKeyProperty = null,
    IReadOnlyList<ScenarioDependencyNodeDto>? Children = null);

public sealed record ScenarioDependencyDto(
    ScenarioDependencyNodeDto Root);
