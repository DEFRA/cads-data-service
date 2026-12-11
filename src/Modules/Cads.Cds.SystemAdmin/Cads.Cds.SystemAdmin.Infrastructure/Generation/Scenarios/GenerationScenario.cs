using Cads.Cds.BuildingBlocks.Application.Imports.Domain.Enums;
using Cads.Cds.BuildingBlocks.Application.Imports.Utilities;
using Cads.Cds.SystemAdmin.Application.Generation.Commands;
using Cads.Cds.SystemAdmin.Application.Generation.Contexts;
using Cads.Cds.SystemAdmin.Application.Generation.Scenarios;
using Cads.Cds.SystemAdmin.Application.Generation.Utils;
using Cads.Cds.SystemAdmin.Core.DTOs.Generation;
using Cads.Cds.SystemAdmin.Core.Exceptions;
using Cads.Cds.SystemAdmin.Infrastructure.Generation.Extensions;
using Cads.Cds.SystemAdmin.Infrastructure.Generation.Models;
using Cads.Cds.SystemAdmin.Infrastructure.Generation.Rules;
using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace Cads.Cds.SystemAdmin.Infrastructure.Generation.Scenarios;

public abstract class GenerationScenario<T>(string name,
    ImportActionType importActionType,
    DbContext dbContext,
    IFileNameGenerator fileNameGenerator,
    IFileAssembler fileAssembler,
    IBusinessKeysAllocator businessKeysAllocator) : IGenerationScenario
    where T : class, new()
{
    public string Name { get; init; } = name;

    public string TableName { get; init; } = dbContext.GetTableName<T>();

    public ImportActionType ImportActionType { get; init; } = importActionType;

    protected virtual RuleBuilder<T>? OverrideRulesBuilder { get; init; }

    protected virtual Func<CreateGenerationRequestDto, T, GenerationRowContext, T>? Transform { get; init; }

    protected virtual IReadOnlyDictionary<string, ColumnDefinition> ColumnDefinitions => EntityExtensions.ResolveColumnDefinitions<T>();

    protected virtual IReadOnlyDictionary<string, ColumnDefinition> OverrideColumnDefinitions(IReadOnlyDictionary<string, ColumnDefinition> defaultColumnDefinitions)
    {
        return defaultColumnDefinitions;
    }

    public async Task<CreateGenerationResponseDto> ExecuteAsync(CreateGenerationRequestDto request, GenerationContext context, CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();

        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(context);

        // Additional validation to ensure that the request is appropriate for the scenario type
        ValidateRequest(request);

        var contentGenerator = new ContentGenerator<T>(dbContext, OverrideRulesBuilder, Transform, [.. OverrideColumnDefinitions(ColumnDefinitions).Select(x => x.Value)]);

        // Rows asked for via RowCount get newly allocated keys (bulk: every row; delta: the "I" rows).
        // Update/delete keys are supplied by the caller and appended after the inserts.
        var inserts = request.RowCount > 0
            ? await businessKeysAllocator.AllocateAsync(request.RowCount.Value, ct)
            : [];

        request.InsertBusinessKeys = inserts;
        request.BusinessKeys = [.. inserts, .. request.UpdateBusinessKeys ?? [], .. request.DeleteBusinessKeys ?? []];

        if (context.Rows?.Count == 0)
        {
            context = new GenerationContext
            {
                Rows = [.. request.BusinessKeys.Select(businessKey => new GenerationRowContext(businessKey, new Dictionary<string, decimal>()))]
            };
        }

        var seed = Random.Shared.Next();
        var rows = contentGenerator.Generate(request, context, seed);
        var fileCreatedDateTime = DateTime.UtcNow;
        var fileName = fileNameGenerator.Create(
            new CreateFileNameCommand
            {
                App = CtsmFilenameGenerator.App,
                Env = CtsmFilenameGenerator.Env,
                Type = ImportActionType,
                BatchId = request.BatchId.ToString("D5", CultureInfo.InvariantCulture),
                TableName = TableName,
                Timestamp = fileCreatedDateTime
            });

        var parsedFileName = CtsmFilenameParser.Parse(fileName);

        var content = fileAssembler.Create(fileName, fileCreatedDateTime, rows);

        return new CreateGenerationResponseDto
        {
            FileName = fileName,
            GroupKey = parsedFileName!.GetGroupKey(),
            Content = content,
            BusinessKeys = request.BusinessKeys,
            InsertedBusinessKeys = request.InsertBusinessKeys
        };
    }

    private void ValidateRequest(CreateGenerationRequestDto request)
    {
        switch (ImportActionType)
        {
            case ImportActionType.Bulk:

                if (!request.RowCount.HasValue)
                {
                    throw new GenerationValidationException("Row count is required for a bulk scenario.");
                }

                if (request.RowCount is not > 0)
                {
                    throw new GenerationValidationException("Row count must be greater than zero for a bulk scenario.");
                }

                break;

            case ImportActionType.Delta:

                if (!(request.RowCount > 0
                    || request.UpdateBusinessKeys?.Any() == true
                    || request.DeleteBusinessKeys?.Any() == true))
                {
                    throw new GenerationValidationException("Delta scenarios need a row count and/or update/delete business keys.");
                }

                break;

            default:
                throw new NotSupportedException($"Import action type '{ImportActionType}' is not supported.");
        }
    }
}