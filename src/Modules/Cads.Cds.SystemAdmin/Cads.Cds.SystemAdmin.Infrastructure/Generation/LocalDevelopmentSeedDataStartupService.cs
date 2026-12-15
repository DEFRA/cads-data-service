using Cads.Cds.SystemAdmin.Infrastructure.Data.GraphQL.Schemas.Cads.Contexts;
using Cads.Cds.SystemAdmin.Infrastructure.Data.GraphQL.Schemas.Cts.Contexts;
using Cads.Cds.SystemAdmin.Infrastructure.Data.GraphQL.Schemas.CtsAudit.Contexts;
using Cads.Cds.SystemAdmin.Infrastructure.Data.GraphQL.Schemas.CtsTransactions.Contexts;
using Cads.Cds.SystemAdmin.Infrastructure.Persistance.Contexts;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace Cads.Cds.SystemAdmin.Infrastructure.Generation;

internal sealed class LocalDevelopmentSeedDataStartupService(
    IServiceScopeFactory scopeFactory,
    IConfiguration configuration,
    IHostEnvironment environment,
    ILogger<LocalDevelopmentSeedDataStartupService> logger) : IHostedService
{
    private const string ConfigurationSection = "Modules:SystemAdmin:LocalDevelopmentSeedData";

    public async Task StartAsync(CancellationToken cancellationToken)
    {
        if (!environment.IsDevelopment())
        {
            throw new InvalidOperationException(
                $"'{ConfigurationSection}:Enabled' can only be enabled in the Development environment.");
        }

        var rowsPerTable = configuration.GetValue($"{ConfigurationSection}:RowsPerTable", 1);
        var seed = configuration.GetValue($"{ConfigurationSection}:Seed", 1);
        var outputDirectory = configuration.GetValue<string>($"{ConfigurationSection}:OutputDirectory");
        if (string.IsNullOrWhiteSpace(outputDirectory))
            outputDirectory = Path.Combine(AppContext.BaseDirectory, "seed-data");

        await using var scope = scopeFactory.CreateAsyncScope();
        var services = scope.ServiceProvider;
        var contexts = new DbContext[]
        {
            services.GetRequiredService<SystemAdminReadDbContext>(),
            services.GetRequiredService<SystemAdminWriteDbContext>(),
            services.GetRequiredService<CadsGQDbContext>(),
            services.GetRequiredService<CtsGQDbContext>(),
            services.GetRequiredService<CtsAuditGQDbContext>(),
            services.GetRequiredService<CtsTransactionsGQDbContext>()
        };
        var includedDbContextTypes = ResolveIncludedDbContextTypes(
            contexts,
            configuration.GetSection($"{ConfigurationSection}:IncludedDbContexts").Get<string[]>()
                ?? DefaultIncludedDbContextNames);

        await TruncateLocalDevelopmentDataAsync(contexts[1], cancellationToken);

        var files = await LocalDevelopmentSeedDataGenerator.GenerateAsync(
            outputDirectory,
            contexts,
            rowsPerTable,
            seed,
            cancellationToken,
            includedDbContextTypes);
        var filesByContext = files.ToDictionary(Path.GetFileName, StringComparer.Ordinal);

        foreach (var dbContext in contexts
                     .Where(context => context is not SystemAdminReadDbContext
                         && includedDbContextTypes.Contains(context.GetType()))
                     .OrderBy(context => context switch
                     {
                         CadsGQDbContext => 0,
                         CtsTransactionsGQDbContext => 1,
                         CtsGQDbContext => 2,
                         CtsAuditGQDbContext => 3,
                         _ => 4
                     }))
        {
            cancellationToken.ThrowIfCancellationRequested();
            var fileName = $"{dbContext.GetType().Name}.seed.json";
            if (!filesByContext.TryGetValue(fileName, out var filePath))
                throw new InvalidOperationException($"Generated seed file for '{dbContext.GetType().Name}' was not returned.");

            var importedRows = await LocalDevelopmentSeedDataImporter.ImportAsync(
                filePath,
                dbContext,
                cancellationToken: cancellationToken,
                logger: logger);
            logger.LogInformation(
                "Imported {RowCount} local development seed rows for {DbContext} from {SeedFile}",
                importedRows,
                dbContext.GetType().Name,
                filePath);
        }

        logger.LogInformation(
            "Generated local development seed files for {DbContextCount} DbContexts in {OutputDirectory}",
            files.Count,
            outputDirectory);
    }

    private static readonly string[] DefaultIncludedDbContextNames =
    [
        nameof(CadsGQDbContext),
        nameof(CtsAuditGQDbContext),
        nameof(CtsGQDbContext),
        nameof(CtsTransactionsGQDbContext)
    ];

    private static IReadOnlySet<Type> ResolveIncludedDbContextTypes(
        IReadOnlyCollection<DbContext> contexts,
        IReadOnlyCollection<string> configuredNames)
    {
        if (configuredNames.Count == 0)
            throw new InvalidOperationException($"'{ConfigurationSection}:IncludedDbContexts' must include at least one DbContext.");

        var includedTypes = new HashSet<Type>();
        foreach (var configuredName in configuredNames)
        {
            if (string.IsNullOrWhiteSpace(configuredName))
                throw new InvalidOperationException($"'{ConfigurationSection}:IncludedDbContexts' cannot contain an empty name.");

            var matchedContext = contexts.SingleOrDefault(context =>
                string.Equals(context.GetType().Name, configuredName, StringComparison.Ordinal)
                || string.Equals(context.GetType().FullName, configuredName, StringComparison.Ordinal));
            if (matchedContext is null)
            {
                throw new InvalidOperationException(
                    $"Configured included DbContext '{configuredName}' is not one of the registered local seed DbContexts.");
            }

            includedTypes.Add(matchedContext.GetType());
        }

        return includedTypes;
    }

    private static async Task TruncateLocalDevelopmentDataAsync(
        DbContext dbContext,
        CancellationToken cancellationToken)
    {
        await using var transaction = await dbContext.Database.BeginTransactionAsync(cancellationToken);
        var connection = dbContext.Database.GetDbConnection();
        string[] procedures =
        [
            "CALL cads.truncate_all_tables();",
            "CALL cads.cts_truncate_all_tables();",
            "CALL cads.cts_audit_truncate_all_tables();",
            "CALL cads.cts_transactions_truncate_all_tables();"
        ];

        foreach (var procedure in procedures)
        {
            await using var command = connection.CreateCommand();
            command.Transaction = transaction.GetDbTransaction();
            command.CommandText = procedure;
            await command.ExecuteNonQueryAsync(cancellationToken);
        }

        await transaction.CommitAsync(cancellationToken);
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
