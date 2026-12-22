using Cads.Cds.BuildingBlocks.Application.Queries;
using Cads.Cds.MiBff.Core.DTOs.Reports;

namespace Cads.Cds.MiBff.Application.Queries.Reports;

public class GetUserReportGroupsQuery : IQuery<IEnumerable<ReportGroupDto>>
{
    public required string Identifier { get; set; }
}