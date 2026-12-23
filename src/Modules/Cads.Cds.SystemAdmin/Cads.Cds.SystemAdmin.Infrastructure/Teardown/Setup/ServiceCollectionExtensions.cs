using Cads.Cds.SystemAdmin.Application.Teardown.Channels;
using Cads.Cds.SystemAdmin.Application.Teardown.Orchestrators;
using Cads.Cds.SystemAdmin.Infrastructure.Teardown.Channels;
using Cads.Cds.SystemAdmin.Infrastructure.Teardown.Orchestrators;
using Cads.Cds.SystemAdmin.Infrastructure.Teardown.Services;
using Microsoft.Extensions.DependencyInjection;

namespace Cads.Cds.SystemAdmin.Infrastructure.Teardown.Setup;

public static class ServiceCollectionExtensions
{
    public static void AddSystemAdminTeardown(this IServiceCollection services)
    {
        services.AddSingleton<TeardownJobQueue>();
        services.AddSingleton<ITeardownJobQueue>(sp => sp.GetRequiredService<TeardownJobQueue>());
        services.AddScoped<ITeardownOrchestrator, TeardownOrchestrator>();
        services.AddHostedService<TeardownJobBackgroundService>();
    }
}