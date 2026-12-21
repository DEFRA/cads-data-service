using Cads.Cds.BuildingBlocks.Application.Queries;
using Cads.Cds.MiBff.Application.Reports.Authorisation;
using Cads.Cds.MiBff.Core.DTOs.Reports;

namespace Cads.Cds.MiBff.Application.Queries.Reports;

public class GetUserReportGroupsQueryHandler(IReportAccessService service)
    : QueryHandler<GetUserReportGroupsQuery, ReportGroupDto>
{
    protected override Task<IEnumerable<ReportGroupDto>> FetchAsync(GetUserReportGroupsQuery request, CancellationToken cancellationToken)
    {
        return service.GetUserReportGroupsAsync(request.Identifier, cancellationToken);
    }
}