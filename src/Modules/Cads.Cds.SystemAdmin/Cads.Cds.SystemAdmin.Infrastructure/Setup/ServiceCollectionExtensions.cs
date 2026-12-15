using Cads.Cds.SystemAdmin.Infrastructure.Data.Setup;
using Cads.Cds.SystemAdmin.Infrastructure.DbAdmin.Setup;
using Cads.Cds.SystemAdmin.Infrastructure.Generation;
using Cads.Cds.SystemAdmin.Infrastructure.Generation.Setup;
using Cads.Cds.SystemAdmin.Infrastructure.Messaging.Setup;
using Cads.Cds.SystemAdmin.Infrastructure.Persistance.Setup;
using Cads.Cds.SystemAdmin.Infrastructure.Promotion.Setup;
using Cads.Cds.SystemAdmin.Infrastructure.SqsAdmin.Setup;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Cads.Cds.SystemAdmin.Infrastructure.Setup;

public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddSystemAdminInfrastructureLayer(this IServiceCollection services, IConfiguration config)
    {
        services.ConfigureSystemAdminPersistence();
        services.AddSystemAdminMessaging(config);
        services.ConfigureSystemAdminGeneration();
        services.ConfigureSystemAdminData(config);
        services.AddSystemAdminDbAdminLayer();
        services.AddSystemAdminSqsAdminLayer(config);
        services.AddSystemAdminPromotion(config);

        if (config.GetValue("Modules:SystemAdmin:LocalDevelopmentSeedData:Enabled", false))
            services.AddHostedService<LocalDevelopmentSeedDataStartupService>();

        return services;
    }
}