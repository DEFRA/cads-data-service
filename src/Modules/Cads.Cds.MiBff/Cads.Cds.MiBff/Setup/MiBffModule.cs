using Cads.Cds.BuildingBlocks.Infrastructure.Setup;
using Cads.Cds.MiBff.Application.Setup;
using Cads.Cds.MiBff.Core.Configuration;
using Cads.Cds.MiBff.Controllers;
using Cads.Cds.MiBff.Controllers.Authorisation.Setup;
using Cads.Cds.MiBff.Infrastructure.Messaging.Setup;
using Cads.Cds.MiBff.Infrastructure.Reports.Jobs.Setup;
using Cads.Cds.MiBff.Infrastructure.Setup;
using Cads.Cds.MiBff.Infrastructure.Storage.Configuration;
using Cads.Cds.MiBff.Infrastructure.Storage.Setup;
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

        services.AddMiBffInfrastructureLayer();

        services.AddMiBffApplicationLayer(config);

        services.AddMiBffMessaging();

        var enableReporting = config.GetValue(
            $"{ModuleConfigurationSection.ModuleSectionName}:{nameof(MiBffModuleConfiguration.EnableReporting)}", true);

        if (enableReporting)
        {
            services.ConfigureMiBffReportJobProcessing();

            services.AddMiBffReportingMessaging(config);

            services.AddMiBffReportingStorage(config);
        }
        else
        {
            services.Configure<MvcOptions>(options => options.Conventions.Add(new DisableReportJobsConvention()));

            services.AddSingleton<MiBffStorageConfiguration>(_ =>
                throw new InvalidOperationException("MiBff reporting storage is disabled."));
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