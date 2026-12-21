using Cads.Cds.MiBff.Core.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Cads.Cds.MiBff.Infrastructure.Persistence.EntityConfigurations;

public class MiEffectiveReportGroupPermissionConfiguration : IEntityTypeConfiguration<MiEffectiveReportGroupPermission>
{
    public void Configure(EntityTypeBuilder<MiEffectiveReportGroupPermission> builder)
    {
        builder.HasKey(x => new { x.ExternalSubject, x.GroupKey });

        builder.Property(x => x.GroupId).HasColumnName("group_id");
        builder.Property(x => x.GroupKey).HasColumnName("group_key");
        builder.Property(x => x.Title).HasColumnName("title");
        builder.Property(x => x.DisplayOrder).HasColumnName("display_order");
        builder.Property(x => x.ExternalSubject).HasColumnName("external_subject");
        builder.Property(x => x.Granted).HasColumnName("granted");
    }
}