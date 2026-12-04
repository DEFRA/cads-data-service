using Cads.Cds.MiBff.Core.Configuration;
using Cads.Cds.MiBff.Infrastructure.Messaging.Setup;
using Cads.Cds.MiBff.Infrastructure.Reports.Jobs.Setup;
using Cads.Cds.MiBff.Infrastructure.Storage.Configuration;
using Cads.Cds.MiBff.Infrastructure.Storage.Setup;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Cads.Cds.MiBff.Infrastructure.Reports.Setup;

public static class ServiceCollectionExtensions
{
    public static void ConfigureMiReporting(this IServiceCollection services, IConfiguration configuration)
    {
        var enableReporting = configuration.GetValue(
            $"{ModuleConfigurationSection.ModuleSectionName}:{nameof(MiBffModuleConfiguration.EnableReporting)}", true);

        if (enableReporting)
        {
            services.ConfigureMiBffReportJobProcessing();

            services.AddMiBffReportingMessaging(configuration);

            services.AddMiBffReportingStorage(configuration);
        }
        else
        {
            services.AddSingleton<MiBffStorageConfiguration>(_ =>
                throw new InvalidOperationException("MiBff reporting storage is disabled."));
        }
    }
}