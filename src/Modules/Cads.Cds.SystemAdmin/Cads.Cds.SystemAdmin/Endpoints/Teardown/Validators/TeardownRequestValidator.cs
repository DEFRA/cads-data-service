using Cads.Cds.SystemAdmin.Endpoints.Teardown.Requests;
using FluentValidation;

namespace Cads.Cds.SystemAdmin.Endpoints.Teardown.Validators;

public sealed class TeardownRequestValidator
    : AbstractValidator<TeardownRequest>
{
    public TeardownRequestValidator()
    {
        RuleFor(x => x.GroupKey)
            .NotEmpty()
            .WithMessage("Group key is required.");
    }
}