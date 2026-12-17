using Cads.Cds.MiBff.Core.DTOs.Reports;

namespace Cads.Cds.MiBff.Application.Queries.Reports;

public class GbCattleDateRangeQuery(string reportKey, DateOnly startDate, DateOnly endDate)
    : GetReportQuery<FileReportResult>(reportKey)
{
    public DateOnly StartDate { get; init; } = startDate;
    public DateOnly EndDate { get; init; } = endDate;
}