using Cads.Cds.MiBff.Application.Queries.Reports;
using Cads.Cds.MiBff.Application.Queries.Reports.Validators;
using FluentAssertions;
using FluentValidation.Results;

namespace Cads.Cds.MiBff.Application.Tests.Unit.Queries.Reports;

public class GetGbCattleDateRangeQueryValidatorTests
{
    [Theory]
    [InlineData(GetGbCattleDeathsQuery.ExpectedKey)]
    [InlineData(GetGbCattleRegistrationsQuery.ExpectedKey)]
    [InlineData(GetGbCattleImportsQuery.ExpectedKey)]
    public void Validate_DateRanges_EnforcesBoundaries(string reportKey)
    {
        var currentYear = DateTime.UtcNow.Year;
        var cases = new (DateOnly Start, DateOnly End, string? ErrorProperty)[]
        {
            (new(1998, 1, 1), new(1998, 1, 2), null),
            (new(currentYear, 1, 1), new(currentYear, 12, 31), null),
            (new(2020, 2, 29), new(2023, 2, 28), null),
            (new(2020, 2, 29), new(2023, 3, 1), ""),
            (new(2020, 1, 1), new(2023, 1, 2), ""),
            (new(2020, 1, 1), new(2020, 1, 1), "StartDate"),
            (new(2020, 1, 2), new(2020, 1, 1), "StartDate"),
            (new(1997, 12, 31), new(1998, 1, 1), "StartDate.Year"),
            (new(1997, 1, 1), new(1997, 1, 2), "EndDate.Year"),
            (new(currentYear + 1, 1, 1), new(currentYear + 1, 1, 2), "StartDate.Year"),
            (new(currentYear, 12, 31), new(currentYear + 1, 1, 1), "EndDate.Year")
        };

        foreach (var (start, end, errorProperty) in cases)
        {
            var result = Validate(reportKey, reportKey, start, end);

            if (errorProperty is null)
                result.IsValid.Should().BeTrue($"{start} to {end} is a valid range for {reportKey}");
            else
                result.Errors.Should().Contain(error => error.PropertyName == errorProperty,
                    $"{start} to {end} is invalid for {reportKey}");
        }
    }

    [Theory]
    [InlineData(GetGbCattleDeathsQuery.ExpectedKey)]
    [InlineData(GetGbCattleRegistrationsQuery.ExpectedKey)]
    [InlineData(GetGbCattleImportsQuery.ExpectedKey)]
    public void Validate_WrongReportKey_HasValidationError(string reportKey)
    {
        var result = Validate(reportKey, "wrong_key", new DateOnly(2020, 1, 1), new DateOnly(2021, 1, 1));

        result.Errors.Should().ContainSingle(error => error.PropertyName == "ReportKey");
    }

    private static ValidationResult Validate(string reportType, string reportKey, DateOnly start, DateOnly end) =>
        reportType switch
        {

            GetGbCattleDeathsQuery.ExpectedKey => new GetGbCattleDeathsQueryValidator().Validate(new GetGbCattleDeathsQuery(reportKey, start, end)),
            GetGbCattleRegistrationsQuery.ExpectedKey => new GetGbCattleRegistrationsQueryValidator().Validate(new GetGbCattleRegistrationsQuery(reportKey, start, end)),
            GetGbCattleImportsQuery.ExpectedKey => new GetGbCattleImportsQueryValidator().Validate(new GetGbCattleImportsQuery(reportKey, start, end)),
            _ => throw new ArgumentOutOfRangeException(nameof(reportType))
        };
}