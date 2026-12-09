using Cads.Cds.BuildingBlocks.Testing.Support.TestFixtures.Containers;

namespace Cads.Cds.MiBff.Tests.Integration.TestFixtures;

[CollectionDefinition("MiBffReportJobCleanupIntegration", DisableParallelization = true)]
public class ReportJobCleanupCollection : ICollectionFixture<ReportCleanupFixture>;

// No application container: its cleanup worker would race the explicit claims in these tests.
public class ReportCleanupFixture : IAsyncLifetime
{
    public PostgresFixture Postgres { get; }
    public LocalStackFixture LocalStack { get; }

    public ReportCleanupFixture()
    {
        var network = $"report-job-cleanup-{Guid.NewGuid():N}";
        Postgres = new PostgresFixture(network);
        LocalStack = new LocalStackFixture(network);
    }

    public async ValueTask InitializeAsync()
    {
        await Postgres.InitializeAsync();
        await LocalStack.InitializeAsync();
    }

    public async ValueTask DisposeAsync()
    {
        try
        {
            await LocalStack.DisposeAsync();
        }
        finally
        {
            await Postgres.DisposeAsync();
        }
        GC.SuppressFinalize(this);
    }
}