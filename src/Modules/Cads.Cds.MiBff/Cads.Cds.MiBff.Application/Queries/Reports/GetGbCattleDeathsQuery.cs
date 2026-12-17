namespace Cads.Cds.MiBff.Application.Queries.Reports;

public class GetGbCattleDeathsQuery(string reportKey, DateOnly startDate, DateOnly endDate)
    : GbCattleDateRangeQuery(reportKey, startDate, endDate)
{
    public const string ExpectedKey = "gb_cattle_deaths";
}