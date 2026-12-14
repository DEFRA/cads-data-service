using Cads.Cds.BuildingBlocks.Application.Imports.Utilities;
using Cads.Cds.SystemAdmin.Endpoints.Generation.Requests;
using FluentValidation;

namespace Cads.Cds.SystemAdmin.Endpoints.Generation.Validators;

public sealed class CreateDependencyGenerationRequestValidator
    : AbstractValidator<CreateDependencyGenerationRequest>
{
    public CreateDependencyGenerationRequestValidator()
    {
        RuleFor(x => x.Scenario)
            .NotEmpty()
            .WithMessage("Scenario is required.");

        RuleFor(x => x.RowCount)
            .NotNull()
            .WithMessage("Row count is required when generating dependencies.");

        RuleFor(x => x.RowCount)
            .GreaterThan(0)
            .When(x => x.RowCount.HasValue)
            .WithMessage("Row count must be greater than zero.");

        RuleFor(x => x.BatchId)
            .InclusiveBetween(CtsmFilenameGenerator.MinBatchId, CtsmFilenameGenerator.MaxBatchId)
            .WithMessage($"Batch ID must be between {CtsmFilenameGenerator.MinBatchId} and {CtsmFilenameGenerator.MaxBatchId}.");

        RuleFor(x => x.UpdateBusinessKeys)
            .Null()
            .WithMessage("Update business keys are not supported when generating dependencies.");

        RuleFor(x => x.DeleteBusinessKeys)
            .Null()
            .WithMessage("Delete business keys are not supported when generating dependencies.");

        RuleForEach(x => x.DependencyOverrides!)
            .Must(o => o.Value.UpdateBusinessKeys is null && o.Value.DeleteBusinessKeys is null)
            .WithMessage("Update and delete business keys are not supported in dependency overrides.");
    }
}