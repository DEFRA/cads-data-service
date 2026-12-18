using System.Text.Json.Serialization;

namespace Cads.Cds.MiBff.Application.Reports.Requests;

public class GetDateRangeReportRequest : GetReportRequest
{
    [JsonPropertyName("startDate")]
    public DateOnly StartDate { get; set; }
    [JsonPropertyName("endDate")]
    public DateOnly EndDate { get; set; }
}