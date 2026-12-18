using Cads.Cds.MiBff.Core.Domain.Entities;
using Cads.Cds.MiBff.Core.DTOs.Reports;

namespace Cads.Cds.MiBff.Application.Reports.Mappings;

public static class ReportGroupDtoMapper
{
    public static ReportGroupDto Map(MiEffectiveReportGroupPermission permission) => new()
    {
        GroupId = permission.GroupId,
        GroupKey = permission.GroupKey,
        Title = permission.Title,
        DisplayOrder = permission.DisplayOrder
    };
}