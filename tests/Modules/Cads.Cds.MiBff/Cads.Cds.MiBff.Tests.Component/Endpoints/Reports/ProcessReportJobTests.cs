using Amazon.S3.Model;
using Cads.Cds.BuildingBlocks.Infrastructure.Storage.Abstractions;
using Cads.Cds.MiBff.Application.Queries.Reports;
using Cads.Cds.MiBff.Application.Reports.Jobs;
using Cads.Cds.MiBff.Application.Reports.Storage;
using Cads.Cds.MiBff.Core.Domain.Entities;
using Cads.Cds.MiBff.Infrastructure.Storage.Clients;
using Cads.Cds.MiBff.Testing.Support.Fakes.Repositories;
using Cads.Cds.MiBff.Tests.Component.TestFixtures;
using FluentAssertions;
using FluentValidation;
using Microsoft.Extensions.DependencyInjection;
using Moq;
using System.Net;
using System.Text.Json;

namespace Cads.Cds.MiBff.Tests.Component.Endpoints.Reports;

public class ProcessReportJobTests
{
    [Theory]
    [InlineData(GetGbCattleDeathsQuery.ExpectedKey, "{\"startDate\":\"2001-01-01\",\"endDate\":\"2002-01-01\"}")]
    [InlineData(GetGbCattleRegistrationsQuery.ExpectedKey, "{\"startDate\":\"2001-01-01\",\"endDate\":\"2002-01-01\"}")]
    [InlineData(GetGbCattleImportsQuery.ExpectedKey, "{\"startDate\":\"2025-01-01\",\"endDate\":\"2025-12-31\"}")]
    public async Task GivenPendingJob_WhenProcessed_ThenJsonIsStoredInReportsBucketAndJobCompletes(
        string reportKey, string requestPayload)
    {
        await using var factory = new MiBffWebApplicationFactory(useFakeAuth: true);
        _ = factory.CreateClient(); // start the host so S3 clients are configured

        byte[]? uploaded = null;
        PutObjectRequest? request = null;
        factory.AmazonS3Mock
            .Setup(s => s.PutObjectAsync(It.IsAny<PutObjectRequest>(), It.IsAny<CancellationToken>()))
            .Callback((PutObjectRequest r, CancellationToken _) =>
            {
                request = r;
                using var copy = new MemoryStream();
                r.InputStream.CopyTo(copy);
                uploaded = copy.ToArray();
            })
            .ReturnsAsync(new PutObjectResponse { HttpStatusCode = HttpStatusCode.OK });

        await using var scope = factory.Services.CreateAsyncScope();
        var repository = scope.ServiceProvider.GetRequiredService<FakeMiReportJobRepository>();
        var processor = scope.ServiceProvider.GetRequiredService<IReportJobProcessor>();

        var jobId = Guid.NewGuid();
        await repository.CreateJobWithOutboxAsync(
            new MiReportJob
            {
                ReportJobId = jobId,
                ReportKey = reportKey,
                ExternalSubject = "user@example.test",
                RequestPayload = requestPayload,
                Status = ReportJobStatus.Pending
            },
            new MiReportJobOutbox { OutboxId = Guid.NewGuid(), ReportJobId = jobId, Subject = "ReportJobRequested", Payload = "{}" },
            TestContext.Current.CancellationToken);

        await processor.ProcessAsync(jobId, TestContext.Current.CancellationToken);

        var job = await repository.GetByReportJobIdAsync(jobId, TestContext.Current.CancellationToken);
        job!.Status.Should().Be(ReportJobStatus.Complete);

        var clients = factory.Services.GetRequiredService<IS3ClientFactory>();
        request.Should().NotBeNull();
        request!.BucketName.Should().Be(clients.GetClientInfo<CadsMiReportStorageClient>().BucketName);
        request.Key.Should().Be(ReportStorageKeys.Json(reportKey, jobId));
        request.ContentType.Should().Be("application/json");
        request.ServerSideEncryptionMethod.Should().BeNull();
        job.S3Key.Should().Be(request.Key);

        uploaded.Should().NotBeNull();
        using var document = JsonDocument.Parse(uploaded!);
        document.RootElement.ValueKind.Should().Be(JsonValueKind.Array);
        document.RootElement.GetArrayLength().Should().BeGreaterThan(0);
    }

    [Theory]
    [InlineData(GetGbCattleDeathsQuery.ExpectedKey, "{\"startDate\":\"1997-01-01\",\"endDate\":\"1998-01-01\"}")]
    [InlineData(GetGbCattleRegistrationsQuery.ExpectedKey, "{\"startDate\":\"2024-05-01\",\"endDate\":\"2024-04-01\"}")]
    [InlineData(GetGbCattleRegistrationsQuery.ExpectedKey, "{\"startDate\":\"2024-04-01\",\"endDate\":\"2024-04-01\"}")]
    [InlineData(GetGbCattleImportsQuery.ExpectedKey, "{\"startDate\":\"2000-01-01\",\"endDate\":\"2003-01-02\"}")]
    public async Task GivenInvalidParameters_WhenProcessed_ThenJobFailsWithoutUploading(string reportKey, string requestPayload)
    {
        await using var factory = new MiBffWebApplicationFactory(useFakeAuth: true);
        using var client = factory.CreateClient();
        await using var scope = factory.Services.CreateAsyncScope();
        var repository = scope.ServiceProvider.GetRequiredService<FakeMiReportJobRepository>();
        var processor = scope.ServiceProvider.GetRequiredService<IReportJobProcessor>();

        var jobId = Guid.NewGuid();
        await repository.CreateJobWithOutboxAsync(
            new MiReportJob
            {
                ReportJobId = jobId,
                ReportKey = reportKey,
                ExternalSubject = "user@example.test",
                RequestPayload = requestPayload,
                Status = ReportJobStatus.Pending
            },
            new MiReportJobOutbox { OutboxId = Guid.NewGuid(), ReportJobId = jobId, Subject = "ReportJobRequested", Payload = "{}" },
            TestContext.Current.CancellationToken);

        var act = () => processor.ProcessAsync(jobId, TestContext.Current.CancellationToken);

        await act.Should().ThrowAsync<ValidationException>();
        var job = await repository.GetByReportJobIdAsync(jobId, TestContext.Current.CancellationToken);
        job!.Status.Should().Be(ReportJobStatus.Failed);
        factory.AmazonS3Mock.Verify(
            s => s.PutObjectAsync(It.IsAny<PutObjectRequest>(), It.IsAny<CancellationToken>()), Times.Never);
    }
}