using Cads.Cds.BuildingBlocks.Infrastructure.Persistence.Repositories;
using Cads.Cds.MiBff.Core.Domain.Entities;
using Cads.Cds.MiBff.Core.Domain.Repositories;
using Cads.Cds.MiBff.Infrastructure.Persistence.Contexts;
using Microsoft.EntityFrameworkCore;

namespace Cads.Cds.MiBff.Infrastructure.Persistence.Repositories;

public class MiEffectiveReportPermissionRepository(MiBffReadDbContext dbContext)
    : EFReadOnlyRepository<MiEffectiveReportPermission, MiBffReadDbContext>(dbContext), IMiEffectiveReportPermissionRepository
{
    public async Task<IReadOnlyList<MiEffectiveReportGroupPermission>> GetActiveGroupsByExternalSubjectAsync(
        string externalSubject,
        CancellationToken cancellationToken = default)
    {
        externalSubject = externalSubject.ToLower();
        return await DbContext.GetMiEffectiveReportGroupPermission(externalSubject, null)
            .AsNoTracking()
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<MiEffectiveReportPermission>> GetActiveByExternalSubjectAsync(
        string externalSubject,
        string? groupKey,
        CancellationToken cancellationToken = default)
    {
        externalSubject = externalSubject.ToLower();
        return await DbContext.GetMiEffectiveReportPermission(externalSubject, groupKey, null)
            .AsNoTracking()
            .Where(x => x.IsActive)
            .ToListAsync(cancellationToken);
    }

    public async Task<bool> HasReportAccessAsync(
        string externalSubject,
        string reportKey,
        CancellationToken cancellationToken = default)
    {
        externalSubject = externalSubject.ToLower();
        return await DbContext.GetMiEffectiveReportPermission(externalSubject, null, reportKey)
            .AsNoTracking()
            .AnyAsync(x => x.IsActive, cancellationToken);
    }
}