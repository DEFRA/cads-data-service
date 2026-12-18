using AutoFixture.Kernel;
using Cads.Cds.MiBff.Core.Domain.Entities;

namespace Cads.Cds.MiBff.Testing.Support.SpecimenBuilders;

public class MiEffectiveReportGroupPermissionBuilder(
    List<MiReportGroup> reportGroups,
    List<MiUser> users) : ISpecimenBuilder
{
    private readonly Queue<(MiReportGroup reportGroup, MiUser user)> _pairs = new(
        from u in users
        from r in reportGroups
        select (r, u)
    );

    public object Create(object request, ISpecimenContext context)
    {
        if (request is Type type && type == typeof(MiEffectiveReportGroupPermission))
        {
            if (_pairs.Count == 0)
                return new NoSpecimen();

            var (reportGroup, user) = _pairs.Dequeue();

            return new MiEffectiveReportGroupPermission
            {
                GroupId = reportGroup.GroupId,
                GroupKey = reportGroup.GroupKey,
                Title = reportGroup.Title,
                DisplayOrder = _pairs.Count,
                ExternalSubject = user.ExternalSubject,
                Granted = true
            };
        }

        return new NoSpecimen();
    }
}