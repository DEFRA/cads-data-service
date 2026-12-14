using Amazon.S3;
using Amazon.S3.Model;
using Cads.Cds.BuildingBlocks.Application.Encryption;
using Cads.Cds.BuildingBlocks.Infrastructure.Storage.Abstractions;
using Cads.Cds.BuildingBlocks.Infrastructure.Storage.Factories;
using Cads.Cds.BuildingBlocks.Testing.Support.TestFixtures.Containers;
using Cads.Cds.MiBff.Application.Reports.Storage;
using Cads.Cds.MiBff.Application.Uow;
using Cads.Cds.MiBff.Core.Domain.Entities;
using Cads.Cds.MiBff.Core.Domain.Repositories;
using Cads.Cds.MiBff.Infrastructure.Persistence.Contexts;
using Cads.Cds.MiBff.Infrastructure.Persistence.Repositories;
using Cads.Cds.MiBff.Infrastructure.Reports.Jobs.Services;
using Cads.Cds.MiBff.Infrastructure.Storage.Clients;
using Cads.Cds.MiBff.Infrastructure.Storage.Configuration;
using Cads.Cds.MiBff.Infrastructure.Storage.Services;
using Cads.Cds.MiBff.Testing.Support.Fakes.Uow;
using Cads.Cds.MiBff.Tests.Integration.TestFixtures;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Moq;
using System.Net;

namespace Cads.Cds.MiBff.Tests.Integration.Repositories;

[Collection("MiBffReportJobCleanupIntegration"), Trait("Dependence", "testcontainers")]
public class ReportCleanupTests(ReportCleanupFixture fixture)
    : IAsyncLifetime
{
    private readonly List<Guid> _jobIds = [];
    private static CancellationToken CancellationToken => TestContext.Current.CancellationToken;

    public ValueTask InitializeAsync() => ValueTask.CompletedTask;

    public async ValueTask DisposeAsync()
    {
        await using var context = CreateContext();
        await context.ReportJobs.Where(j => _jobIds.Contains(j.ReportJobId)).ExecuteDeleteAsync();
        GC.SuppressFinalize(this);
    }

    [Fact]
    public async Task Claim_UsesExactThirtyMinuteBoundaryAndExcludesOtherStatuses()
    {
        var boundary = await SeedAsync();
        var recent = await SeedAsync();
        foreach (var status in new[]
                 {
                     ReportJobStatus.Pending, ReportJobStatus.Processing, ReportJobStatus.Failed,
                     ReportJobStatus.Expiring, ReportJobStatus.Expired
                 })
        {
            await SeedAsync(status);
        }

        await using var context = CreateContext();
        await using var transaction = await context.Database.BeginTransactionAsync(CancellationToken);
        await context.Database.ExecuteSqlInterpolatedAsync(
            $"UPDATE cads.mi_report_job SET updated_at = NOW() - INTERVAL '30 minutes' WHERE report_job_id = {boundary.ReportJobId}",
            CancellationToken);
        await context.Database.ExecuteSqlInterpolatedAsync(
            $"UPDATE cads.mi_report_job SET updated_at = NOW() - INTERVAL '30 minutes' + INTERVAL '1 microsecond' WHERE report_job_id = {recent.ReportJobId}",
            CancellationToken);

        var claimed = await CreateRepository(context).ClaimExpiringJobsAsync(50, CancellationToken);

        claimed.Should().ContainSingle().Which.ReportJobId.Should().Be(boundary.ReportJobId);
        claimed[0].Status.Should().Be(ReportJobStatus.Expiring);
        var databaseNow = await context.Database.SqlQuery<DateTimeOffset>($"SELECT NOW() AS \"Value\"")
            .SingleAsync(CancellationToken);
        claimed[0].UpdatedAt.Should().Be(databaseNow);
        await transaction.CommitAsync(CancellationToken);
    }

    [Fact]
    public async Task Claim_ConcurrentReplicas_ClaimEachJobExactlyOnce()
    {
        var jobs = new List<MiReportJob>();
        for (var i = 0; i < 30; i++)
            jobs.Add(await SeedAsync());

        var tasks = Enumerable.Range(0, 5).Select(async _ =>
        {
            await using var context = CreateContext();
            return await CreateRepository(context).ClaimExpiringJobsAsync(10, CancellationToken);
        });

        var batches = await Task.WhenAll(tasks);

        batches.SelectMany(b => b.Select(j => j.ReportJobId)).Should()
            .OnlyHaveUniqueItems().And.BeEquivalentTo(jobs.Select(j => j.ReportJobId));
        await using var verification = CreateContext();
        var statuses = await verification.ReportJobs.Where(j => _jobIds.Contains(j.ReportJobId))
            .Select(j => j.Status).ToListAsync(CancellationToken);
        statuses.Should().AllBe(ReportJobStatus.Expiring);
        (await CreateRepository(verification).ClaimExpiringJobsAsync(50, CancellationToken)).Should().BeEmpty();
    }

    [Fact]
    public async Task Claim_LimitsBatchAndClaimsOldestFirst()
    {
        var oldest = await SeedAsync(ageMinutes: 90);
        var middle = await SeedAsync(ageMinutes: 60);
        var newest = await SeedAsync(ageMinutes: 31);
        await using var context = CreateContext();
        var repository = CreateRepository(context);

        var batch = await repository.ClaimExpiringJobsAsync(2, CancellationToken);
        var remaining = await repository.ClaimExpiringJobsAsync(2, CancellationToken);

        batch.Select(j => j.ReportJobId).Should().BeEquivalentTo([oldest.ReportJobId, middle.ReportJobId]);
        remaining.Should().ContainSingle().Which.ReportJobId.Should().Be(newest.ReportJobId);
    }

    [Fact]
    public async Task Claim_SkipsJobLockedForXlsxPublicationUntilTransactionEnds()
    {
        var job = await SeedAsync();
        await using var publicationContext = CreateContext();
        await using var transaction = await publicationContext.Database.BeginTransactionAsync(CancellationToken);
        var locked = await CreateRepository(publicationContext)
            .GetByReportJobIdForUpdateAsync(job.ReportJobId, CancellationToken);
        locked.Should().NotBeNull();

        await using var cleanupContext = CreateContext();
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(CancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(10));
        var repository = CreateRepository(cleanupContext);

        (await repository.ClaimExpiringJobsAsync(50, timeout.Token)).Should().BeEmpty();
        await transaction.CommitAsync(CancellationToken);
        (await repository.ClaimExpiringJobsAsync(50, CancellationToken))
            .Should().ContainSingle().Which.ReportJobId.Should().Be(job.ReportJobId);
    }

    [Fact]
    public async Task Cleanup_WithRealPostgresAndS3_DeletesBothBucketsAndExpiresJobsIncludingMissingXlsx()
    {
        var withXlsx = await SeedAsync();
        var withoutXlsx = await SeedAsync();
        var s3 = fixture.LocalStack.S3Client;
        var s3Factory = new S3ClientFactory();
        s3Factory.RegisterMockClient<MiBffInternalStorageClient>(
            LocalStackFixture.CadsInternalBucketName, false, s3);
        s3Factory.RegisterMockClient<CadsMiReportStorageClient>(
            LocalStackFixture.CadsMiReportsBucketName, false, s3);
        var config = new MiBffStorageConfiguration
        {
            CadsMiReports = new CadsMiReportsConfigurationDetails
            {
                BucketName = LocalStackFixture.CadsMiReportsBucketName,
                PresignedUrlExpiryMinutes = 15
            }
        };
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddDbContext<MiBffWriteDbContext>(o => o.UseNpgsql(fixture.Postgres.HostConnectionString));
        services.AddScoped<IMiBffUnitOfWork, FakeMiBffUnitOfWork>();
        services.AddScoped<IMiReportJobRepository, MiReportJobRepository>();
        services.AddSingleton<IS3ClientFactory>(s3Factory);
        services.AddSingleton(config);
        services.AddSingleton(Mock.Of<IFileEncryptor>());
        services.AddTransient<IReportFileStore, S3ReportFileStore>();
        services.AddTransient<ICadsMiReportPublisher, CadsMiReportPublisher>();
        services.AddSingleton<ReportCleanupService>();
        await using var provider = services.BuildServiceProvider();

        foreach (var job in new[] { withXlsx, withoutXlsx })
        {
            await s3.PutObjectAsync(new PutObjectRequest
            {
                BucketName = LocalStackFixture.CadsInternalBucketName,
                Key = job.S3Key,
                ContentBody = "stored query data"
            }, CancellationToken);
        }
        using var content = new MemoryStream([1, 2, 3]);
        await provider.GetRequiredService<ICadsMiReportPublisher>()
            .PublishXlsxAsync(withXlsx.ReportKey, withXlsx.ReportJobId, content, CancellationToken);

        await provider.GetRequiredService<ReportCleanupService>().RunOnceAsync(CancellationToken);

        await using var context = CreateContext();
        var statuses = await context.ReportJobs.Where(j => _jobIds.Contains(j.ReportJobId))
            .Select(j => j.Status).ToListAsync(CancellationToken);
        statuses.Should().HaveCount(2).And.AllBe(ReportJobStatus.Expired);
        foreach (var job in new[] { withXlsx, withoutXlsx })
        {
            await AssertMissingAsync(LocalStackFixture.CadsInternalBucketName, job.S3Key!);
            await AssertMissingAsync(LocalStackFixture.CadsMiReportsBucketName,
                $"reports/{job.ReportKey}/{job.ReportJobId}/{job.ReportKey}.xlsx");
        }
    }

    private async Task AssertMissingAsync(string bucket, string key)
    {
        var act = () => fixture.LocalStack.S3Client.GetObjectMetadataAsync(bucket, key, CancellationToken);
        (await act.Should().ThrowAsync<AmazonS3Exception>()).Which.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    private async Task<MiReportJob> SeedAsync(string status = ReportJobStatus.Complete, int ageMinutes = 60)
    {
        var id = Guid.NewGuid();
        var job = new MiReportJob
        {
            ReportJobId = id,
            ReportKey = "gb_cattle_deaths",
            ExternalSubject = "cleanup-integration-test",
            RequestPayload = "{\"startDate\":\"2024-01-01\",\"endDate\":\"2024-12-31\"}",
            Status = status,
            S3Key = $"mibff-reports/gbcattledeaths/{id}",
            CreatedAt = DateTimeOffset.UtcNow.AddHours(-2),
            UpdatedAt = DateTimeOffset.UtcNow.AddMinutes(-ageMinutes)
        };
        await using var context = CreateContext();
        context.ReportJobs.Add(job);
        await context.SaveChangesAsync(CancellationToken);
        _jobIds.Add(id);
        return job;
    }

    private MiBffWriteDbContext CreateContext() => new(
        new DbContextOptionsBuilder<MiBffWriteDbContext>()
            .UseNpgsql(fixture.Postgres.HostConnectionString).Options);

    private static MiReportJobRepository CreateRepository(MiBffWriteDbContext context) =>
        new(context, new FakeMiBffUnitOfWork(context));
}