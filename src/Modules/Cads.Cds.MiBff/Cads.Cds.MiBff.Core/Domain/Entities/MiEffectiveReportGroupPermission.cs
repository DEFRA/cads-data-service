namespace Cads.Cds.MiBff.Core.Domain.Entities;

public class MiEffectiveReportGroupPermission
{
    public Guid GroupId { get; set; }

    public required string GroupKey { get; set; }

    public required string Title { get; set; }

    public int DisplayOrder { get; set; }

    public required string ExternalSubject { get; set; }

    public bool Granted { get; set; }
}