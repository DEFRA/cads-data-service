using Cads.Cds.BuildingBlocks.Application.Imports.Domain.Enums;
using Cads.Cds.SystemAdmin.Application.Generation.Contexts;
using Cads.Cds.SystemAdmin.Core.DTOs.Generation;

namespace Cads.Cds.SystemAdmin.Application.Generation.Scenarios;

public interface IGenerationScenario
{
    string Name { get; }

    string TableName { get; }

    ImportActionType ImportActionType { get; }

    Task<CreateGenerationResponseDto> ExecuteAsync(CreateGenerationRequestDto request, GenerationContext context, CancellationToken ct = default);
}