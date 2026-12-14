using Amazon.S3;
using Amazon.S3.Model;
using Cads.Cds.BuildingBlocks.Infrastructure.Storage.Abstractions;
using Cads.Cds.BuildingBlocks.Testing.Support.Utilities.Logging;
using Cads.Cds.MiBff.Application.Queries.Reports;
using Cads.Cds.MiBff.Application.Reports.Jobs;
using Cads.Cds.MiBff.Application.Reports.Storage;
using Cads.Cds.MiBff.Core.Domain.Entities;
using Cads.Cds.MiBff.Infrastructure.Reports.Jobs.Services;
using Cads.Cds.MiBff.Infrastructure.Storage.Clients;
using Cads.Cds.MiBff.Testing.Support.Fakes.Repositories;
using Cads.Cds.MiBff.Tests.Component.TestFixtures;
using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Moq;
using System.Net;

namespace Cads.Cds.MiBff.Tests.Component.Reports;

public class ReportCleanupTests
{
    private static async Task<MiReportJob> SeedAsync(
        MiBffWebApplicationFactory factory,
        string status = ReportJobStatus.Complete,
        int ageMinutes = 31,
        string reportKey = GetGbCattleDeathsQuery.ExpectedKey,
        bool storedKey = true)
    {
        var job = new MiReportJob
        {
            ReportJobId = Guid.NewGuid(),
            ReportKey = reportKey,
            ExternalSubject = "cleanup-test-user",
            RequestPayload = "{\"startDate\":\"2024-04-01\",\"endDate\":\"2024-05-01\"}",
            Status = status,
            CreatedAt = DateTimeOffset.UtcNow.AddMinutes(-60),
            UpdatedAt = DateTimeOffset.UtcNow.AddMinutes(-ageMinutes)
        };
        using var scope = factory.Services.CreateScope();
        var queryBuilder = scope.ServiceProvider.GetRequiredService<IReportJobQueryBuilder>();
        if (storedKey)
            job.S3Key = ReportStorageKeys.For(queryBuilder.Build(job).GetType(), job.ReportJobId);

        await factory.Services.GetRequiredService<FakeMiReportJobRepository>().CreateJobWithOutboxAsync(
            job,
            new MiReportJobOutbox
            {
                OutboxId = Guid.NewGuid(),
                ReportJobId = job.ReportJobId,
                Subject = "report.job.requested",
                Payload = "{}"
            }, TestContext.Current.CancellationToken);
        return job;
    }

    [Theory]
    [InlineData(GetGbCattleDeathsQuery.ExpectedKey, true)]
    [InlineData(GetGbCattleRegistrationsQuery.ExpectedKey, false)]
    [InlineData(GetGbCattleImportsQuery.ExpectedKey, true)]
    public async Task Cleanup_DeletesInternalThenExternalAndMarksExpired(string reportKey, bool xlsxExists)
    {
        await using var factory = new MiBffWebApplicationFactory();
        using var client = factory.CreateClient();
        var job = await SeedAsync(factory, reportKey: reportKey);
        var externalKey = $"reports/{reportKey}/{job.ReportJobId}/{reportKey}.xlsx";
        var objects = new HashSet<string> { job.S3Key! };
        if (xlsxExists)
            objects.Add(externalKey);

        var deleted = new List<(string Bucket, string Key)>();
        factory.AmazonS3Mock
            .Setup(s => s.DeleteObjectAsync(It.IsAny<DeleteObjectRequest>(), It.IsAny<CancellationToken>()))
            .Callback((DeleteObjectRequest request, CancellationToken _) =>
            {
                job.Status.Should().Be(ReportJobStatus.Expiring);
                deleted.Add((request.BucketName, request.Key));
                objects.Remove(request.Key);
            })
            .ReturnsAsync(new DeleteObjectResponse { HttpStatusCode = HttpStatusCode.NoContent });

        await factory.Services.GetRequiredService<ReportCleanupService>().RunOnceAsync(TestContext.Current.CancellationToken);

        var clients = factory.Services.GetRequiredService<IS3ClientFactory>();
        deleted.Should().Equal(
            (clients.GetClientInfo<MiBffInternalStorageClient>().BucketName, job.S3Key!),
            (clients.GetClientInfo<CadsMiReportStorageClient>().BucketName, externalKey));
        objects.Should().BeEmpty();
        job.Status.Should().Be(ReportJobStatus.Expired);
        job.Error.Should().BeNull();
        job.UpdatedAt.Should().BeCloseTo(DateTimeOffset.UtcNow, TimeSpan.FromSeconds(5));
    }

    [Fact]
    public async Task Cleanup_WithoutStoredKey_ReusesQueryKeyBuilder()
    {
        await using var factory = new MiBffWebApplicationFactory();
        using var client = factory.CreateClient();
        var job = await SeedAsync(factory, storedKey: false);
        factory.AmazonS3Mock.Setup(s => s.DeleteObjectAsync(It.IsAny<DeleteObjectRequest>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new DeleteObjectResponse());

        await factory.Services.GetRequiredService<ReportCleanupService>().RunOnceAsync(TestContext.Current.CancellationToken);

        factory.AmazonS3Mock.Verify(s => s.DeleteObjectAsync(
            It.Is<DeleteObjectRequest>(r => r.Key == $"mibff-reports/gbcattledeaths/{job.ReportJobId}"),
            It.IsAny<CancellationToken>()), Times.Once);
        job.Status.Should().Be(ReportJobStatus.Expired);
    }

    [Theory]
    [InlineData(ReportJobStatus.Complete, 29)]
    [InlineData(ReportJobStatus.Pending, 60)]
    [InlineData(ReportJobStatus.Processing, 60)]
    [InlineData(ReportJobStatus.Failed, 60)]
    [InlineData(ReportJobStatus.Expiring, 60)]
    [InlineData(ReportJobStatus.Expired, 60)]
    public async Task Cleanup_IneligibleJob_DoesNotDeleteOrChangeStatus(string status, int ageMinutes)
    {
        await using var factory = new MiBffWebApplicationFactory();
        using var client = factory.CreateClient();
        var job = await SeedAsync(factory, status, ageMinutes);

        await factory.Services.GetRequiredService<ReportCleanupService>().RunOnceAsync(TestContext.Current.CancellationToken);

        job.Status.Should().Be(status);
        factory.AmazonS3Mock.Verify(s => s.DeleteObjectAsync(
            It.IsAny<DeleteObjectRequest>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Theory]
    [InlineData(true, "deleting internal query data")]
    [InlineData(false, "deleting external XLSX")]
    public async Task Cleanup_DeletionFails_RecordsFailureContinuesOtherJobsAndDoesNotRetry(bool failInternal, string stage)
    {
        var logger = new Mock<ILogger<ReportCleanupService>>().EnableAllLogLevels();
        await using var factory = new MiBffWebApplicationFactory();
        factory.OverrideService(services => services.AddSingleton(logger.Object));
        using var client = factory.CreateClient();
        var failedJob = await SeedAsync(factory, ageMinutes: 60);
        var healthyJob = await SeedAsync(factory, ageMinutes: 50);
        var failedExternalKey = $"reports/{failedJob.ReportKey}/{failedJob.ReportJobId}/{failedJob.ReportKey}.xlsx";
        var failedKey = failInternal ? failedJob.S3Key! : failedExternalKey;
        factory.AmazonS3Mock
            .Setup(s => s.DeleteObjectAsync(It.IsAny<DeleteObjectRequest>(), It.IsAny<CancellationToken>()))
            .Returns((DeleteObjectRequest request, CancellationToken _) => request.Key == failedKey
                ? Task.FromException<DeleteObjectResponse>(new AmazonS3Exception("access denied") { StatusCode = HttpStatusCode.Forbidden })
                : Task.FromResult(new DeleteObjectResponse()));
        var service = factory.Services.GetRequiredService<ReportCleanupService>();

        await service.RunOnceAsync(TestContext.Current.CancellationToken);
        await service.RunOnceAsync(TestContext.Current.CancellationToken);

        failedJob.Status.Should().Be(ReportJobStatus.Failed);
        failedJob.Error.Should().Be($"Report cleanup failed while {stage}: access denied");
        healthyJob.Status.Should().Be(ReportJobStatus.Expired);
        factory.AmazonS3Mock.Verify(s => s.DeleteObjectAsync(
            It.Is<DeleteObjectRequest>(r => r.Key == failedKey), It.IsAny<CancellationToken>()), Times.Once);
        if (failInternal)
        {
            factory.AmazonS3Mock.Verify(s => s.DeleteObjectAsync(
                It.Is<DeleteObjectRequest>(r => r.Key == failedExternalKey), It.IsAny<CancellationToken>()), Times.Never);
        }
        logger.Verify(l => l.Log(LogLevel.Error, It.IsAny<EventId>(),
            It.Is<It.IsAnyType>((state, _) => state.ToString()!.Contains(failedJob.ReportJobId.ToString())
                && state.ToString()!.Contains(stage)),
            It.IsAny<Exception>(), It.IsAny<Func<It.IsAnyType, Exception?, string>>()), Times.Once);
    }

    [Fact]
    public async Task Cleanup_CancelledAfterClaim_MarksAllClaimedJobsFailed()
    {
        await using var factory = new MiBffWebApplicationFactory();
        using var client = factory.CreateClient();
        var first = await SeedAsync(factory, ageMinutes: 60);
        var second = await SeedAsync(factory, ageMinutes: 50);
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        factory.AmazonS3Mock
            .Setup(s => s.DeleteObjectAsync(It.IsAny<DeleteObjectRequest>(), It.IsAny<CancellationToken>()))
            .Returns((DeleteObjectRequest _, CancellationToken ct) =>
            {
                cancellation.Cancel();
                return Task.FromCanceled<DeleteObjectResponse>(ct);
            });

        await factory.Services.GetRequiredService<ReportCleanupService>().RunOnceAsync(cancellation.Token);

        first.Status.Should().Be(ReportJobStatus.Failed);
        second.Status.Should().Be(ReportJobStatus.Failed);
        first.Error.Should().Contain("deleting internal query data");
        second.Error.Should().Contain("deleting internal query data");
    }
}