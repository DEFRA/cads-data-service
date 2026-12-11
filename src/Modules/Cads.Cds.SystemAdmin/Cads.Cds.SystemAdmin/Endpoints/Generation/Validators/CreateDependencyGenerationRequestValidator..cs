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

        RuleFor(x => x)
            .Must(r => r.RowCount.HasValue || r.UpdateBusinessKeys is not null || r.DeleteBusinessKeys is not null)
            .WithMessage("Provide RowCount and/or UpdateBusinessKeys/DeleteBusinessKeys.");

        RuleFor(x => x.RowCount)
            .GreaterThan(0)
            .When(x => x.RowCount.HasValue)
            .WithMessage("Row count must be greater than zero.");

        RuleFor(x => x.BatchId)
            .InclusiveBetween(CtsmFilenameGenerator.MinBatchId, CtsmFilenameGenerator.MaxBatchId)
            .WithMessage($"Batch ID must be between {CtsmFilenameGenerator.MinBatchId} and {CtsmFilenameGenerator.MaxBatchId}.");

        RuleFor(x => x.UpdateBusinessKeys)
            .NotEmpty()
            .When(x => x.UpdateBusinessKeys is not null)
            .WithMessage("Update business keys cannot be empty when supplied.");

        RuleFor(x => x.DeleteBusinessKeys)
            .NotEmpty()
            .When(x => x.DeleteBusinessKeys is not null)
            .WithMessage("Delete business keys cannot be empty when supplied.");

        RuleFor(x => x.UpdateBusinessKeys)
            .Must(keys => keys!.Distinct().Count() == keys!.Count())
            .When(x => x.UpdateBusinessKeys is not null)
            .WithMessage("Update business keys must be unique.");

        RuleFor(x => x.DeleteBusinessKeys)
            .Must(keys => keys!.Distinct().Count() == keys!.Count())
            .When(x => x.DeleteBusinessKeys is not null)
            .WithMessage("Delete business keys must be unique.");

        RuleFor(x => x)
            .Must(r => !(r.UpdateBusinessKeys ?? []).Intersect(r.DeleteBusinessKeys ?? []).Any())
            .WithMessage("A business key cannot be both updated and deleted in the same file.");
    }
}