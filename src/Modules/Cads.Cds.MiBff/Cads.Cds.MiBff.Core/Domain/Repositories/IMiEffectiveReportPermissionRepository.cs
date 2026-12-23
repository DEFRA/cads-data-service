using Cads.Cds.BuildingBlocks.Core.Persistence;
using Cads.Cds.MiBff.Core.Domain.Entities;

namespace Cads.Cds.MiBff.Core.Domain.Repositories;

public interface IMiEffectiveReportPermissionRepository : IReadOnlyRepository<MiEffectiveReportPermission>
{
    Task<IReadOnlyList<MiEffectiveReportGroupPermission>> GetActiveGroupsByExternalSubjectAsync(
        string externalSubject,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<MiEffectiveReportPermission>> GetActiveByExternalSubjectAsync(
        string externalSubject,
        string? groupKey,
        CancellationToken cancellationToken = default);

    Task<bool> HasReportAccessAsync(
        string externalSubject,
        string reportKey,
        CancellationToken cancellationToken = default);
}