using Cads.Cds.MiBff.Application.Reports.Storage;
using FluentAssertions;

namespace Cads.Cds.MiBff.Application.Tests.Unit.Reports.Storage;

public class ReportStorageKeysTests
{
    private static readonly Guid JobId = Guid.Parse("3f2b8c1e-0d4a-4b6e-9a1f-2c3d4e5f6a7b");

    [Fact]
    public void Json_BuildsExpectedKey()
    {
        ReportStorageKeys.Json("gb_cattle_deaths", JobId)
            .Should().Be("reports/gb_cattle_deaths/3f2b8c1e-0d4a-4b6e-9a1f-2c3d4e5f6a7b/gb_cattle_deaths.json");
    }

    [Fact]
    public void Xlsx_BuildsExpectedKey()
    {
        ReportStorageKeys.Xlsx("gb_cattle_deaths", JobId)
            .Should().Be("reports/gb_cattle_deaths/3f2b8c1e-0d4a-4b6e-9a1f-2c3d4e5f6a7b/gb_cattle_deaths.xlsx");
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" ")]
    public void Json_WhenReportKeyMissing_Throws(string? reportKey)
    {
        var act = () => ReportStorageKeys.Json(reportKey!, JobId);

        act.Should().Throw<ArgumentException>();
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" ")]
    public void Xlsx_WhenReportKeyMissing_Throws(string? reportKey)
    {
        var act = () => ReportStorageKeys.Xlsx(reportKey!, JobId);

        act.Should().Throw<ArgumentException>();
    }
}