using Cads.Cds.SystemAdmin.Core.DTOs.Generation;

namespace Cads.Cds.SystemAdmin.Infrastructure.Generation.Scenarios;

public static class ScenarioFactory
{
    public static ScenarioDependencyDto CreateScenarioDependencies(CreateGenerationRequestDto request)
    {
        System.ArgumentNullException.ThrowIfNull(request);

        return new ScenarioDependencyDto(
            Root: new ScenarioDependencyNodeDto(
                Scenario: request.Scenario,
                BatchId: request.BatchId,
                RowCount: request.RowCount,
                UpdateBusinessKeys: request.UpdateBusinessKeys,
                DeleteBusinessKeys: request.DeleteBusinessKeys
            ));
    }

    public static ScenarioDependencyDto CreateScenarioDependencies(CreateDependencyGenerationRequestDto request)
    {
        System.ArgumentNullException.ThrowIfNull(request);

        switch (request.Scenario)
        {
            case "ct_location_bulk_scenario":
                var dependencyOverride = request.DependencyOverrides is not null
                    && request.DependencyOverrides.TryGetValue("ct_location_identifier_bulk_scenario", out var overrideRequest)
                    ? overrideRequest
                    : null;

                return new ScenarioDependencyDto(
                    Root: new ScenarioDependencyNodeDto(
                        Scenario: request.Scenario,
                        BatchId: request.BatchId,
                        RowCount: request.RowCount,
                        Children:
                        [
                            new ScenarioDependencyNodeDto(
                                Scenario: "ct_location_identifier_bulk_scenario",
                                BatchId: dependencyOverride?.BatchId ?? request.BatchId,
                                RowCount: dependencyOverride?.RowCount ?? request.RowCount,
                                ParentKeyProperty: "LidLocId",
                                Children: []
                            ),
                            new ScenarioDependencyNodeDto(
                                Scenario: "ct_location_party_rel_bulk_scenario",
                                BatchId: dependencyOverride?.BatchId ?? request.BatchId,
                                RowCount: dependencyOverride?.RowCount ?? request.RowCount,
                                ParentKeyProperty: "LprLocId",
                                Children: []
                            ),
                             new ScenarioDependencyNodeDto(
                                Scenario: "ct_location_relationship_bulk_scenario",
                                BatchId: dependencyOverride?.BatchId ?? request.BatchId,
                                RowCount: dependencyOverride?.RowCount ?? request.RowCount,
                                ParentKeyProperty: "LlrLocIdParent",
                                Children: [],
                                DistinctForeignKeyProperty: "LlrLocIdChild"
                            )
                        ]));
            default:
                throw new System.ArgumentException($"Unknown scenario: {request.Scenario}");
        }
    }
}