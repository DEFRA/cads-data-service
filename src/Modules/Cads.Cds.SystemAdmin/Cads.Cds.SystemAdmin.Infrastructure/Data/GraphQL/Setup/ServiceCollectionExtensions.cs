using Cads.Cds.SystemAdmin.Infrastructure.Data.GraphQL.Mcp;
using Cads.Cds.SystemAdmin.Infrastructure.Data.GraphQL.Queries;
using Cads.Cds.SystemAdmin.Infrastructure.Data.GraphQL.Schemas.Cads.Contexts;
using Cads.Cds.SystemAdmin.Infrastructure.Data.GraphQL.Schemas.Cts.Contexts;
using Cads.Cds.SystemAdmin.Infrastructure.Data.GraphQL.Schemas.CtsAudit.Contexts;
using Cads.Cds.SystemAdmin.Infrastructure.Data.GraphQL.Schemas.CtsTransactions.Contexts;
using HotChocolate.Execution.Configuration;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using System;

namespace Cads.Cds.SystemAdmin.Infrastructure.Data.GraphQL.Setup;

public static class ServiceCollectionExtensions
{
    private const int MaxExecutionDepth = 4;

    public static IServiceCollection ConfigureSystemAdminGraphQL(this IServiceCollection services, IConfiguration config)
    {
        var enableIntrospection = config.GetValue("Modules:SystemAdmin:EnableGraphQlIntrospection", false);

        services
            .AddGraphQlServerForSchema<CadsGQDbContext, CadsGraphQuery>("CadsSchema", enableIntrospection, MaxExecutionDepth)
            .AddGraphQlServerForSchema<CtsGQDbContext, CtsGraphQuery>("CtsSchema", enableIntrospection, MaxExecutionDepth)
            .AddGraphQlServerForSchema<CtsAuditGQDbContext, CtsAuditGraphQuery>("CtsAuditSchema", enableIntrospection, MaxExecutionDepth)
            .AddGraphQlServerForSchema<CtsTransactionsGQDbContext, CtsTransactionsGraphQuery>("CtsTransactionsSchema", enableIntrospection, MaxExecutionDepth);
          
        return services;
    }

    private static IServiceCollection AddGraphQlServerForSchema<TDbContext, TQuery>(this IServiceCollection services, string schemaName, bool enableIntrospection, int maxExecutionDepth)
        where TDbContext : Microsoft.EntityFrameworkCore.DbContext
        where TQuery : class
    {
        services.AddGraphQLServer(schemaName)
            .AddAuthorization()
            .AllowIntrospectionWhen(enableIntrospection)
            .AddMaxExecutionDepthRule(MaxExecutionDepth, skipIntrospectionFields: true)
            .AddQueryType(q => q.Name("Query"))
            .AddTypeExtension<ErdQuery<TDbContext>>()
            .AddTypeExtension<TQuery>()
            .AddProjections()
            .AddFiltering()
            .AddSorting()
            .AddPagingArguments()
            .AddMcp(configureServerOptions: options =>
            {
                options.InitializationTimeout = TimeSpan.FromSeconds(30);
            })
            .AddMcpStorage(_ => new FileMcpStorage(schemaName));

        return services;
    }

    private static IRequestExecutorBuilder AllowIntrospectionWhen(this IRequestExecutorBuilder builder, bool enabled)
        => enabled ? builder.DisableIntrospection(false) : builder;
}