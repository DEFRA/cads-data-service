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

namespace Cads.Cds.SystemAdmin.Infrastructure.Generation.Scenarios.CtLocationIdentifierScenarios;

public class CtLocationIdentifierDeltaScenario(
    CtsTransactionsGQDbContext dbContext,
    IFileNameGenerator fileNameGenerator,
    IFileAssembler fileAssembler)
    : GenerationScenario<CtLocationIdentifier>("ct_location_identifier_delta_scenario", ImportActionType.Delta, dbContext, fileNameGenerator, fileAssembler)
{
    protected override RuleBuilder<CtLocationIdentifier>? OverrideRulesBuilder { get; init; } =
        new RuleBuilder<CtLocationIdentifier>([])
            .RuleFor(r => r.RecordType, () => "D")
            .RuleFor(r => r.RecordCount, (f) => f.IndexFaker + 1)
            .RuleFor(r => r.LidEffectiveFromDate, () => DateOnly.FromDateTime(DateTime.UtcNow.AddDays(-30)))
            .RuleFor(r => r.LidIdentifier, f => f.Random.String2(14, "ABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789"))
            .RuleFor(r => r.LidFullIdentifier, f => f.Random.String2(17, "ABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789"))
            .RuleFor(r => r.LidSubIdentifier, f => f.Random.String2(2, "0123456789"))
            .RuleFor(r => r.LidEffectiveToDate, () => null)
            .RuleFor(r => r.LidCurrentStatus, () => "A")
            .RuleFor(r => r.LidCurrentModifiedDate, f => DateOnly.FromDateTime(f.Date.Recent()))
            .RuleFor(r => r.LidCurrentUser, () => "FAKE")
            .RuleFor(r => r.LidCurrentPid, () => 1m)
            .RuleFor(r => r.LidCurrentAmendReason, () => "01")
            .RuleFor(r => r.LidVersion, () => 1m);

    // configure the per-item transform for bulk generation
    protected override Func<CreateGenerationRequestDto, CtLocationIdentifier, GenerationRowContext, CtLocationIdentifier>? Transform { get; init; } =
        (request, entity, row) =>
        {
            entity.LidId = row.BusinessKey;
            entity.LidAudType = row.AudType;

            // Monotonic per row so "ascending audit datetime" holds and audit ids cannot collide.
            var seq = (long)(entity.RecordCount ?? 1);
            entity.LidAudDatetime = DateTime.UtcNow.Date.AddSeconds(seq);
            entity.LidAudId = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() * 1000 + seq;

            if (row.ForeignKeys.Count > 0)
            {
                if (!row.ForeignKeys.TryGetValue(
                    nameof(CtLocationIdentifier.LidLocId),
                    out var parentLocationId))
                {
                    throw new GenerationValidationException(
                        $"Missing parent key '{nameof(CtLocationIdentifier.LidLocId)}'.");
                }

                entity.LidLocId = parentLocationId;
            }

            return entity;
        };

    protected override IReadOnlyDictionary<string, ColumnDefinition> OverrideColumnDefinitions(IReadOnlyDictionary<string, ColumnDefinition> defaultColumnDefinitions)
    {
        // Set order for RecordType and RecordCount to ensure they are the first two columns in the generated output
        defaultColumnDefinitions[nameof(CtLocationIdentifier.RecordType)].Order = 0;
        defaultColumnDefinitions[nameof(CtLocationIdentifier.RecordCount)].Order = 1;

        // Exclude columns that should not be visible in the generated output for the bulk scenario
        defaultColumnDefinitions[nameof(CtLocationIdentifier.TransId)].IsVisible = false;
        defaultColumnDefinitions[nameof(CtLocationIdentifier.TransType)].IsVisible = false;
        defaultColumnDefinitions[nameof(CtLocationIdentifier.RowNumber)].IsVisible = false;
        defaultColumnDefinitions[nameof(CtLocationIdentifier.ImportedDate)].IsVisible = false;
        defaultColumnDefinitions[nameof(CtLocationIdentifier.CtsFileImportId)].IsVisible = false;

        return defaultColumnDefinitions;
    }
}