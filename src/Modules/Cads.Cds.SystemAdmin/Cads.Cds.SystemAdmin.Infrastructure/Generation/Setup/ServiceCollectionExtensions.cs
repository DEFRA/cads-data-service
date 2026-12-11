using Cads.Cds.SystemAdmin.Application.Generation.Dispatchers;
using Cads.Cds.SystemAdmin.Application.Generation.Orchestrators;
using Cads.Cds.SystemAdmin.Application.Generation.Scenarios;
using Cads.Cds.SystemAdmin.Application.Generation.Utils;
using Cads.Cds.SystemAdmin.Infrastructure.Generation.Dispatchers;
using Cads.Cds.SystemAdmin.Infrastructure.Generation.Scenarios;
using Cads.Cds.SystemAdmin.Infrastructure.Generation.Utils;
using Microsoft.Extensions.DependencyInjection;
using System.Linq;

namespace Cads.Cds.SystemAdmin.Infrastructure.Generation.Setup;

public static class ServiceCollectionExtensions
{
    public static IServiceCollection ConfigureSystemAdminGeneration(this IServiceCollection services)
    {
        services.RegisterUtils();
        services.RegisterScenarios();
        services.RedisterDispatchers();

        return services;
    }

    private static void RedisterDispatchers(this IServiceCollection services)
    {
        services.AddTransient<IScenarioGenerationDispatcher, ScenarioGenerationDispatcher>();
    }

    private static void RegisterScenarios(this IServiceCollection services)
    {
        var scenarioTypes = typeof(ServiceCollectionExtensions).Assembly.GetTypes()
            .Where(type => type.IsClass
                && !type.IsAbstract
                && !type.ContainsGenericParameters
                && typeof(IGenerationScenario).IsAssignableFrom(type));

        foreach (var scenarioType in scenarioTypes)
        {
            services.AddTransient(typeof(IGenerationScenario), scenarioType);
        }

        services.AddTransient<IScenarioOrchestrator, ScenarioOrchestrator>();
    }

    private static void RegisterUtils(this IServiceCollection services)
    {
        services.AddTransient<IBusinessKeysAllocator, BusinessKeysAllocator>();
        services.AddTransient<IFileAssembler, FileAssembler>();
        services.AddTransient<IFileNameGenerator, FileNameGenerator>();
    }
}