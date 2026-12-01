using Cads.Cds.MiBff.Infrastructure.Authorisation.Setup;
using Cads.Cds.MiBff.Infrastructure.Persistence.Setup;
using Cads.Cds.MiBff.Infrastructure.Reports.Jobs.Setup;
using Microsoft.Extensions.DependencyInjection;

namespace Cads.Cds.MiBff.Infrastructure.Setup;

public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddMiBffInfrastructureLayer(this IServiceCollection services, bool enableReporting = true)
    {
        services.ConfigureMiBffPersistence();

        services.ConfigureMiAuthorisation();

        services.ConfigureMiBffReportJobProcessing(enableReporting);

        return services;
    }
}