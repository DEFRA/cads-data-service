using Cads.Cds.BuildingBlocks.Application.Queries;
using Cads.Cds.MiBff.Core.DTOs.Reports;

namespace Cads.Cds.MiBff.Application.Queries.Reports;

public record GetUserReportPermissionsQuery(string ExternalSubject, string ReportKey) : IQuery<UserReportPermissionsDto>
{
}