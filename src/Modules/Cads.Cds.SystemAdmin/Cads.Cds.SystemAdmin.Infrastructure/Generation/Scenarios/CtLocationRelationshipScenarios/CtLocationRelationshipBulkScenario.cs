using Cads.Cds.BuildingBlocks.Application.Imports.Domain.Enums;
using Cads.Cds.SystemAdmin.Application.Generation.Contexts;
using Cads.Cds.SystemAdmin.Application.Generation.Utils;
using Cads.Cds.SystemAdmin.Core.DTOs.Generation;
using Cads.Cds.SystemAdmin.Core.Exceptions;
using Cads.Cds.SystemAdmin.Infrastructure.Data.GraphQL.Schemas.CtsTransactions.Contexts;
using Cads.Cds.SystemAdmin.Infrastructure.Data.GraphQL.Schemas.CtsTransactions.Entities;
using Cads.Cds.SystemAdmin.Infrastructure.Generation.Models;
using Cads.Cds.SystemAdmin.Infrastructure.Generation.Rules;
using System;
using System.Collections.Generic;

namespace Cads.Cds.SystemAdmin.Infrastructure.Generation.Scenarios.CtLocationRelationshipScenarios;

public class CtLocationRelationshipBulkScenario(
    CtsTransactionsGQDbContext dbContext,
    IFileNameGenerator fileNameGenerator,
    IFileAssembler fileAssembler)
    : GenerationScenario<CtLocationRelationship>("ct_location_relationship_bulk_scenario", ImportActionType.Bulk, dbContext, fileNameGenerator, fileAssembler)
{
    protected override RuleBuilder<CtLocationRelationship>? OverrideRulesBuilder { get; init; } =
        new RuleBuilder<CtLocationRelationship>([])
            .RuleFor(r => r.RecordType, () => "D")
            .RuleFor(r => r.RecordCount, (f) => f.IndexFaker + 1)
            .RuleFor(r => r.LlrLocIdChild, () => 1m)
            .RuleFor(r => r.LlrEffectiveFromDate, () => DateOnly.FromDateTime(DateTime.UtcNow.AddDays(-30)))
            .RuleFor(r => r.LlrCessationReason, () => "01")
            .RuleFor(r => r.LlrComments, () => "FAKE Comments")
            .RuleFor(r => r.LlrLrtId, () => 1m)
            .RuleFor(r => r.LlrEffectiveToDate, () => null)
            .RuleFor(r => r.LlrCurrentStatus, () => "A")
            .RuleFor(r => r.LlrCurrentModifiedDate, f => DateOnly.FromDateTime(f.Date.Recent()))
            .RuleFor(r => r.LlrCurrentUser, () => "FAKE")
            .RuleFor(r => r.LlrCurrentPid, () => 1m)
            .RuleFor(r => r.LlrVersion, () => 1m);

    // configure the per-item transform for bulk generation
    protected override Func<CreateGenerationRequestDto, CtLocationRelationship, GenerationRowContext, CtLocationRelationship>? Transform { get; init; } =
        (request, entity, row) =>
        {
            entity.LlrId = row.BusinessKey;

            if (row.ForeignKeys.Count > 0)
            {
                if (!row.ForeignKeys.TryGetValue(
                    nameof(CtLocationRelationship.LlrLocIdParent),
                    out var parentLocationId))
                {
                    throw new GenerationValidationException(
                        $"Missing parent key '{nameof(CtLocationRelationship.LlrLocIdParent)}'.");
                }

                entity.LlrLocIdParent = parentLocationId;

                if (!row.ForeignKeys.TryGetValue(
                    nameof(CtLocationRelationship.LlrLocIdChild),
                    out var childLocationId))
                {
                    throw new GenerationValidationException(
                        $"Missing child key '{nameof(CtLocationRelationship.LlrLocIdChild)}'.");
                }

                entity.LlrLocIdChild = childLocationId;
            }

            return entity;
        };

    protected override IReadOnlyDictionary<string, ColumnDefinition> OverrideColumnDefinitions(IReadOnlyDictionary<string, ColumnDefinition> defaultColumnDefinitions)
    {
        // Set order for RecordType and RecordCount to ensure they are the first two columns in the generated output
        defaultColumnDefinitions[nameof(CtLocationRelationship.RecordType)].Order = 0;
        defaultColumnDefinitions[nameof(CtLocationRelationship.RecordCount)].Order = 1;

        // Exclude columns that should not be visible in the generated output for the bulk scenario
        defaultColumnDefinitions[nameof(CtLocationRelationship.TransId)].IsVisible = false;
        defaultColumnDefinitions[nameof(CtLocationRelationship.TransType)].IsVisible = false;
        defaultColumnDefinitions[nameof(CtLocationRelationship.RowNumber)].IsVisible = false;
        defaultColumnDefinitions[nameof(CtLocationRelationship.ImportedDate)].IsVisible = false;
        defaultColumnDefinitions[nameof(CtLocationRelationship.CtsFileImportId)].IsVisible = false;
        defaultColumnDefinitions[nameof(CtLocationRelationship.LlrAudId)].IsVisible = false;
        defaultColumnDefinitions[nameof(CtLocationRelationship.LlrAudType)].IsVisible = false;
        defaultColumnDefinitions[nameof(CtLocationRelationship.LlrAudDatetime)].IsVisible = false;

        return defaultColumnDefinitions;
    }
}