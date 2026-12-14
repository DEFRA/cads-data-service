using Cads.Cds.MiBff.Core.DTOs.Reports;

namespace Cads.Cds.MiBff.Application.Queries.Reports;

public class GetGbCattleRegistrationsQuery(string reportKey, DateOnly startDate, DateOnly endDate)
    : GbCattleDateRangeQuery(reportKey, startDate, endDate)
{
    public const string ExpectedKey = "gb_cattle_registrations";
}