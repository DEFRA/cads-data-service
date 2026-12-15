using Cads.Cds.BuildingBlocks.Core.Domain.Imports;
using Cads.Cds.SystemAdmin.Infrastructure.Generation;
using Cads.Cds.SystemAdmin.Infrastructure.Persistance.Contexts;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.Extensions.Logging;

namespace Cads.Cds.SystemAdmin.Infrastructure.Tests.Unit.Generation;

public class LocalDevelopmentSeedDataImporterTests
{
    [Fact]
    public void ShouldAdvanceSequence_ReturnsTrueForIdentityColumn()
    {
        using var dbContext = CreateDbContext();
        var entityType = dbContext.Model.FindEntityType(typeof(FileImport))!;
        var property = entityType.FindProperty(nameof(FileImport.Id))!;

        Assert.True(LocalDevelopmentSeedDataImporter.ShouldAdvanceSequence(entityType, property));
    }

    [Fact]
    public void ShouldAdvanceSequence_ReturnsFalseForTimestampDefault()
    {
        using var dbContext = CreateDbContext();
        var entityType = dbContext.Model.FindEntityType(typeof(FileImport))!;
        var property = entityType.FindProperty(nameof(FileImport.AddedAt))!;

        Assert.True(property.ValueGenerated == ValueGenerated.OnAdd);
        Assert.False(LocalDevelopmentSeedDataImporter.ShouldAdvanceSequence(entityType, property));
    }

    [Fact]
    public async Task ImportAsync_ExcludesDuplicatePrimaryKeysAndLogsExcludedRows()
    {
        var seedFilePath = Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid():N}.seed.json");
        var options = new DbContextOptionsBuilder<SeedTestDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString("N"))
            .Options;
        using var dbContext = new SeedTestDbContext(options);
        var logger = new CapturingLogger();
        var cancellationToken = TestContext.Current.CancellationToken;
        await File.WriteAllTextAsync(seedFilePath,
            "{\"context\":\"SeedTestDbContext\",\"tables\":[{\"schema\":\"seed\",\"table\":\"seed_entity\",\"rows\":[{\"id\":42,\"name\":\"first\",\"created_date\":\"2025-01-01\"},{\"id\":42,\"name\":\"duplicate\",\"created_date\":\"2025-01-02\"}]}]}",
            cancellationToken);

        try
        {
            var importedRows = await LocalDevelopmentSeedDataImporter.ImportAsync(
                seedFilePath,
                dbContext,
                cancellationToken: cancellationToken,
                logger: logger);

            var inserted = Assert.Single(await dbContext.Set<SeedTestEntity>().ToListAsync(cancellationToken));
            Assert.Equal(1, importedRows);
            Assert.Equal("first", inserted.Name);
            Assert.Contains(logger.Warnings, message => message.Contains("seed.seed_entity") && message.Contains("id=42"));
        }
        finally
        {
            File.Delete(seedFilePath);
        }
    }

    private sealed class CapturingLogger : ILogger
    {
        public List<string> Warnings { get; } = [];

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        void ILogger.Log<TState>(
            LogLevel logLevel,
            EventId eventId,
            TState state,
            Exception? exception,
            Func<TState, Exception?, string> formatter)
        {
            if (logLevel == LogLevel.Warning)
                Warnings.Add(formatter(state, exception));
        }
    }

    private static SystemAdminWriteDbContext CreateDbContext()
    {
        var options = new DbContextOptionsBuilder<SystemAdminWriteDbContext>()
            .UseNpgsql("Host=localhost;Database=test;Username=test;Password=test")
            .Options;
        return new SystemAdminWriteDbContext(options);
    }
}
