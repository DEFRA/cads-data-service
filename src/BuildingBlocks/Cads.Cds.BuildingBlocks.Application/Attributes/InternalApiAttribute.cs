using Microsoft.AspNetCore.Mvc;

namespace Cads.Cds.BuildingBlocks.Application.Attributes;

[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method)]
public sealed class InternalApiAttribute : ApiExplorerSettingsAttribute
{
    public InternalApiAttribute() => IgnoreApi = true;
}