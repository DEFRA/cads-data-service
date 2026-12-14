using Amazon.S3.Model;
using Cads.Cds.BuildingBlocks.Application.Encryption;
using Cads.Cds.MiBff.Application.Queries.Reports;
using Cads.Cds.MiBff.Application.Reports.Jobs;
using Cads.Cds.MiBff.Core.Domain.Entities;
using Cads.Cds.MiBff.Testing.Support.Fakes.Repositories;
using Cads.Cds.MiBff.Tests.Component.TestFixtures;
using FluentAssertions;
using FluentValidation;
using Microsoft.Extensions.DependencyInjection;
using Moq;
using System.Net;
using System.Text.Json;

namespace Cads.Cds.MiBff.Tests.Component.Reports;

public class ProcessReportJobTests
{
    [Theory]
    [InlineData(GetGbCattleDeathsQuery.ExpectedKey, "{\"startDate\":\"2001-01-01\",\"endDate\":\"2002-01-01\"}", "gbcattledeaths")]
    [InlineData(GetGbCattleRegistrationsQuery.ExpectedKey, "{\"startDate\":\"2001-01-01\",\"endDate\":\"2002-01-01\"}", "gbcattleregistrations")]
    [InlineData(GetGbCattleImportsQuery.ExpectedKey, "{\"startDate\":\"2025-01-01\",\"endDate\":\"2025-12-31\"}", "gbcattleimports")]
    public async Task GivenPendingJob_WhenProcessed_ThenEncryptedJsonIsStoredAndJobCompletes(
        string reportKey, string requestPayload, string storageSegment)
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
        var encryptor = scope.ServiceProvider.GetRequiredService<IFileEncryptor>();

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

        request.Should().NotBeNull();
        request!.Key.Should().Be($"mibff-reports/{storageSegment}/{jobId}");
        job.S3Key.Should().Be(request.Key);

        // The stored object must not be plaintext JSON, but must decrypt back to it.
        uploaded.Should().NotBeNull();
        var act = () => JsonDocument.Parse(uploaded!);
        act.Should().Throw<JsonException>();

        using var decrypted = new MemoryStream();
        await encryptor.DecryptAsync(new MemoryStream(uploaded!), decrypted, cancellationToken: TestContext.Current.CancellationToken);
        decrypted.Position = 0;

        using var document = await JsonDocument.ParseAsync(decrypted, cancellationToken: TestContext.Current.CancellationToken);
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