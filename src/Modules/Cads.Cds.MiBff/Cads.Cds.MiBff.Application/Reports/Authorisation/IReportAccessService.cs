using Cads.Cds.MiBff.Core.DTOs.Reports;

namespace Cads.Cds.MiBff.Application.Reports.Authorisation;

public interface IReportAccessService
{
    Task<IEnumerable<ReportGroupDto>> GetUserReportGroupsAsync(
        string identifier,
        CancellationToken cancellationToken = default);

    Task<IEnumerable<ReportDto>> GetUserReportsAsync(
        string identifier,
        string? groupKey,
        CancellationToken cancellationToken = default);

    Task<bool> HasReportAccessAsync(
        string externalSubject,
        string reportKey,
        CancellationToken cancellationToken = default);

    Task<IEnumerable<string>> GetUserReportPermissionsAsync(
        string externalSubject,
        string reportKey,
        CancellationToken cancellationToken = default);
}