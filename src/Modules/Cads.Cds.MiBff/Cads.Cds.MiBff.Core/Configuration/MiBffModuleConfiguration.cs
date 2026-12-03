using Cads.Cds.BuildingBlocks.Core.Configuration;

namespace Cads.Cds.MiBff.Core.Configuration;

public class MiBffModuleConfiguration
{
    public bool EnableReporting { get; set; } = true;

    public StaticDataConfig StaticData { get; set; } = new();
}