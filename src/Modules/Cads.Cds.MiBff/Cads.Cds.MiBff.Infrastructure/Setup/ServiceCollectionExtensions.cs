using Cads.Cds.MiBff.Infrastructure.Authorisation.Setup;
using Cads.Cds.MiBff.Infrastructure.Persistence.Setup;
using Cads.Cds.MiBff.Infrastructure.Reports.Setup;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Cads.Cds.MiBff.Infrastructure.Setup;

public static class ServiceCollectionExtensions
{
    public static void AddMiBffInfrastructureLayer(this IServiceCollection services, IConfiguration configuration)
    {
        services.ConfigureMiBffPersistence();

        services.ConfigureMiAuthorisation();
        
        services.ConfigureMiReporting(configuration);
    }
}