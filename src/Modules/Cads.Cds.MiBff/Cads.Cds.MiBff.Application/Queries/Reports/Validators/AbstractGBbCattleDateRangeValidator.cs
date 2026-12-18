using FluentValidation;

namespace Cads.Cds.MiBff.Application.Queries.Reports.Validators;

public abstract class AbstractGBbCattleDateRangeValidator<T> : GetReportQueryValidator<T> where T : GbCattleDateRangeQuery
{
    protected AbstractGBbCattleDateRangeValidator(string expectedReportKey)
        : base(expectedReportKey)
    {
        RuleFor(x => x.StartDate.Year).InclusiveBetween(1998, DateTime.UtcNow.Year);
        RuleFor(x => x.StartDate).LessThan(x => x.EndDate);
        RuleFor(x => x.EndDate.Year).InclusiveBetween(1998, DateTime.UtcNow.Year + 1);
        RuleFor(x => x)
            .Must(x => x.EndDate <= x.StartDate.AddYears(3))
            .When(x => x.EndDate > x.StartDate)
            .WithMessage("The date range between the start date and end date cannot exceed 3 years.");
    }
}