using Cads.Cds.BuildingBlocks.Infrastructure.Setup;
using Cads.Cds.MiBff.Application.Setup;
using Cads.Cds.MiBff.Core.Configuration;
using Cads.Cds.MiBff.Controllers;
using Cads.Cds.MiBff.Controllers.Authorisation.Setup;
using Cads.Cds.MiBff.Infrastructure.Setup;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Cads.Cds.MiBff.Setup;

public sealed class MiBffModule : IModule
{
    public void AddServices(IServiceCollection services, IConfiguration config)
    {
        services.AddReportAuthorizationProviders();

        services.AddMiBffInfrastructureLayer(config);

        services.AddMiBffApplicationLayer(config);

        var enableReporting = config.GetValue(
            $"{ModuleConfigurationSection.ModuleSectionName}:{nameof(MiBffModuleConfiguration.EnableReporting)}", true);
        if (!enableReporting)
        {
            services.Configure<MvcOptions>(options => options.Conventions.Add(new DisableReportJobsConvention()));
        }
    }

    /// <summary>
    /// Add minimal API endpoints here. This excludes standard controllers.
    /// </summary>
    /// <param name="app"></param>
    public void MapEndpoints(IEndpointRouteBuilder app)
    {
    }
}