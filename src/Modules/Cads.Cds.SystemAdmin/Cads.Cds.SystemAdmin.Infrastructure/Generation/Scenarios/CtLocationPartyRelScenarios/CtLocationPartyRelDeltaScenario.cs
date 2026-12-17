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

namespace Cads.Cds.SystemAdmin.Infrastructure.Generation.Scenarios.CtLocationPartyRelsScenarios;

public class CtLocationPartyRelDeltaScenario(
    CtsTransactionsGQDbContext dbContext,
    IFileNameGenerator fileNameGenerator,
    IFileAssembler fileAssembler)
    : GenerationScenario<CtLocationPartyRel>("ct_location_party_rel_delta_scenario", ImportActionType.Delta, dbContext, fileNameGenerator, fileAssembler)
{
    protected override RuleBuilder<CtLocationPartyRel>? OverrideRulesBuilder { get; init; } =
        new RuleBuilder<CtLocationPartyRel>([])
            .RuleFor(r => r.RecordType, () => "D")
            .RuleFor(r => r.RecordCount, f => f.IndexFaker + 1)
            .RuleFor(r => r.LprLptId, () => 1m)
            .RuleFor(r => r.LprParId, () => 1m)
            .RuleFor(r => r.LprEffectiveFromDate, () => DateOnly.FromDateTime(DateTime.UtcNow.AddDays(-30)))
            .RuleFor(r => r.LprEffectiveToDate, () => null)
            .RuleFor(r => r.LprCessationReason, () => "FAKE Reason")
            .RuleFor(r => r.LprComments, () => "FAKE Comments")
            .RuleFor(r => r.LprCurrentUser, () => "FAKE")
            .RuleFor(r => r.LprCurrentModifiedDate, f => DateOnly.FromDateTime(f.Date.Recent()))
            .RuleFor(r => r.LprCurrentStatus, () => "1")
            .RuleFor(r => r.LprCurrentPid, () => 1m)
            .RuleFor(r => r.LprVersion, () => 1m);

    // configure the per-item transform for bulk generation
    protected override Func<CreateGenerationRequestDto, CtLocationPartyRel, GenerationRowContext, CtLocationPartyRel>? Transform { get; init; } =
        (request, entity, row) =>
        {
            entity.LprId = row.BusinessKey;
            entity.LprAudType = row.AudType;

            // Monotonic per row so "ascending audit datetime" holds and audit ids cannot collide.
            var seq = (long)(entity.RecordCount ?? 1);
            entity.LprAudDatetime = DateTime.UtcNow.Date.AddSeconds(seq);
            entity.LprAudId = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() * 1000 + seq;

            if (row.ForeignKeys.Count > 0)
            {
                if (!row.ForeignKeys.TryGetValue(
                    nameof(CtLocationPartyRel.LprLocId),
                    out var parentLocationId))
                {
                    throw new GenerationValidationException(
                        $"Missing parent key '{nameof(CtLocationPartyRel.LprLocId)}'.");
                }

                entity.LprLocId = parentLocationId;
            }

            return entity;
        };

    protected override IReadOnlyDictionary<string, ColumnDefinition> OverrideColumnDefinitions(IReadOnlyDictionary<string, ColumnDefinition> defaultColumnDefinitions)
    {
        // Set order for RecordType and RecordCount to ensure they are the first two columns in the generated output
        defaultColumnDefinitions[nameof(CtLocationIdentifier.RecordType)].Order = 0;
        defaultColumnDefinitions[nameof(CtLocationIdentifier.RecordCount)].Order = 1;

        // Exclude columns that should not be visible in the generated output for the bulk scenario
        defaultColumnDefinitions[nameof(CtLocationPartyRel.TransId)].IsVisible = false;
        defaultColumnDefinitions[nameof(CtLocationPartyRel.TransType)].IsVisible = false;
        defaultColumnDefinitions[nameof(CtLocationPartyRel.RowNumber)].IsVisible = false;
        defaultColumnDefinitions[nameof(CtLocationPartyRel.ImportedDate)].IsVisible = false;
        defaultColumnDefinitions[nameof(CtLocationPartyRel.CtsFileImportId)].IsVisible = false;

        return defaultColumnDefinitions;
    }
}