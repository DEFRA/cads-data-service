using Amazon.S3;
using Amazon.S3.Model;
using Cads.Cds.BuildingBlocks.Testing.Support.Utilities.Authorization;
using Cads.Cds.MiBff.Application.Queries.Reports;
using Cads.Cds.MiBff.Application.Reports.Jobs;
using Cads.Cds.MiBff.Core.Domain.Entities;
using Cads.Cds.MiBff.Testing.Support.Fakes.Repositories;
using Cads.Cds.MiBff.Tests.Component.TestFixtures;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Spreadsheet;
using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using Moq;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace Cads.Cds.MiBff.Tests.Component.Reports;

public class GetReportJobFileStorageTests
{
    private const string PresignedUrl = "https://reports.example.test/signed-url";

    private static string Endpoint(string reportKey, Guid jobId) =>
        $"/api/v1/bff/mi/reports/{reportKey}/job/{jobId}?fileType=xlsx";

    private static string ExpectedKey(string reportKey, Guid jobId) =>
        $"reports/{reportKey}/{jobId}/{reportKey}.xlsx";

    /// <summary>
    /// Wires up the shared AmazonS3Mock so it behaves like a real bucket for both the internal
    /// (encrypted JSON) store and the CadsMiReports (xlsx) store: PutObjectAsync records bytes by key,
    /// GetObjectAsync replays them back, and GetObjectMetadataAsync only succeeds for keys that
    /// have actually been uploaded (so CadsMiReportPublisher's exists-check behaves correctly).
    /// </summary>
    private static void WireUpS3(MiBffWebApplicationFactory factory, Dictionary<string, byte[]> objects)
    {
        factory.AmazonS3Mock
            .Setup(s => s.PutObjectAsync(It.IsAny<PutObjectRequest>(), It.IsAny<CancellationToken>()))
            .Callback((PutObjectRequest request, CancellationToken _) =>
            {
                using var copy = new MemoryStream();
                request.InputStream.CopyTo(copy);
                objects[request.Key] = copy.ToArray();
            })
            .ReturnsAsync(new PutObjectResponse { HttpStatusCode = HttpStatusCode.OK });

        factory.AmazonS3Mock
            .Setup(s => s.GetObjectAsync(It.IsAny<GetObjectRequest>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((GetObjectRequest request, CancellationToken _) => new GetObjectResponse
            {
                HttpStatusCode = HttpStatusCode.OK,
                ResponseStream = new MemoryStream(objects[request.Key])
            });

        factory.AmazonS3Mock
            .Setup(s => s.GetObjectMetadataAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .Returns((string _, string key, CancellationToken _) => objects.ContainsKey(key)
                ? Task.FromResult(new GetObjectMetadataResponse())
                : Task.FromException<GetObjectMetadataResponse>(
                    new AmazonS3Exception("not found") { StatusCode = HttpStatusCode.NotFound }));

        factory.AmazonS3Mock
            .Setup(s => s.GetPreSignedURL(It.IsAny<GetPreSignedUrlRequest>()))
            .Returns(PresignedUrl);
    }

    private static async Task<Guid> SeedCompletedJobAsync(
        MiBffWebApplicationFactory factory,
        string reportKey = GetGbCattleDeathsQuery.ExpectedKey,
        string requestPayload = "{\"startDate\":\"2001-01-01\",\"endDate\":\"2002-01-01\"}")
    {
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

        return jobId;
    }

    [Theory]
    [InlineData(GetGbCattleDeathsQuery.ExpectedKey, "{\"startDate\":\"2001-01-01\",\"endDate\":\"2002-01-01\"}")]
    [InlineData(GetGbCattleRegistrationsQuery.ExpectedKey, "{\"startDate\":\"2001-01-01\",\"endDate\":\"2002-01-01\"}")]
    [InlineData(GetGbCattleImportsQuery.ExpectedKey, "{\"startDate\":\"2025-01-01\",\"endDate\":\"2025-12-31\"}")]
    public async Task GivenCompletedJob_WhenXlsxRequested_UploadsToReportsBucketAndReturnsPresignedDownloadUrl(
        string reportKey, string requestPayload)
    {
        await using var factory = new MiBffWebApplicationFactory(useFakeAuth: true);
        using var client = factory.CreateClient();
        client.AddJwt();

        var objects = new Dictionary<string, byte[]>();
        WireUpS3(factory, objects);

        var jobId = await SeedCompletedJobAsync(factory, reportKey, requestPayload);

        var response = await client.GetAsync(Endpoint(reportKey, jobId), TestContext.Current.CancellationToken);

        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var body = await response.Content.ReadFromJsonAsync<RedirectResponseDto>(TestContext.Current.CancellationToken);
        body.Should().NotBeNull();
        body!.DownloadUrl.Should().Be(PresignedUrl);
        body.ExpiresAt.Should().BeAfter(DateTimeOffset.UtcNow);

        var reportStorageKey = ExpectedKey(reportKey, jobId);
        objects.Should().ContainKey(reportStorageKey);

        using var spreadsheet = SpreadsheetDocument.Open(new MemoryStream(objects[reportStorageKey]), false);
        var worksheetPart = spreadsheet.WorkbookPart!.WorksheetParts.Single();
        worksheetPart.Worksheet!.Descendants<Row>().Count().Should().BeGreaterThan(1);

        factory.AmazonS3Mock.Verify(s => s.PutObjectAsync(
            It.Is<PutObjectRequest>(r => r.Key == reportStorageKey && r.ContentType == "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet"),
            It.IsAny<CancellationToken>()), Times.Once);

        factory.AmazonS3Mock.Verify(s => s.GetPreSignedURL(
            It.Is<GetPreSignedUrlRequest>(r => r.Key == reportStorageKey && r.Verb == HttpVerb.GET)), Times.Once);
    }

    [Theory]
    [InlineData(GetGbCattleDeathsQuery.ExpectedKey, "{\"startDate\":\"2001-01-01\",\"endDate\":\"2002-01-01\"}", "numberOfDeaths")]
    [InlineData(GetGbCattleRegistrationsQuery.ExpectedKey, "{\"startDate\":\"2001-01-01\",\"endDate\":\"2002-01-01\"}", "numberOfBirths")]
    [InlineData(GetGbCattleImportsQuery.ExpectedKey, "{\"startDate\":\"2025-01-01\",\"endDate\":\"2025-12-31\"}", "numberOfImports")]
    public async Task GivenCompletedJob_WhenJsonRequested_ReturnsFullOrPagedReportData(
        string reportKey, string requestPayload, string countProperty)
    {
        await using var factory = new MiBffWebApplicationFactory(useFakeAuth: true);
        using var client = factory.CreateClient();
        client.AddJwt();

        var objects = new Dictionary<string, byte[]>();
        WireUpS3(factory, objects);
        var jobId = await SeedCompletedJobAsync(factory, reportKey, requestPayload);

        var response = await client.GetAsync(
            $"/api/v1/bff/mi/reports/{reportKey}/job/{jobId}?fileType=json", TestContext.Current.CancellationToken);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        using var document = await JsonDocument.ParseAsync(
            await response.Content.ReadAsStreamAsync(TestContext.Current.CancellationToken),
            cancellationToken: TestContext.Current.CancellationToken);
        var payload = document.RootElement;
        payload.ValueKind.Should().Be(JsonValueKind.Array);
        var count = payload.GetArrayLength();
        count.Should().BeGreaterThan(0);
        payload[0].GetProperty(countProperty).ValueKind.Should().Be(JsonValueKind.Number);

        var zeroSizeResponse = await client.GetAsync(
            $"/api/v1/bff/mi/reports/{reportKey}/job/{jobId}?fileType=json&page=2&pageSize=0", TestContext.Current.CancellationToken);
        zeroSizeResponse.StatusCode.Should().Be(HttpStatusCode.OK);
        using var zeroSize = await JsonDocument.ParseAsync(
            await zeroSizeResponse.Content.ReadAsStreamAsync(TestContext.Current.CancellationToken),
            cancellationToken: TestContext.Current.CancellationToken);
        zeroSize.RootElement.GetRawText().Should().Be(payload.GetRawText());

        var firstPageResponse = await client.GetAsync(
            $"/api/v1/bff/mi/reports/{reportKey}/job/{jobId}?fileType=json&pageSize=1", TestContext.Current.CancellationToken);
        firstPageResponse.StatusCode.Should().Be(HttpStatusCode.OK);
        using var firstPage = await JsonDocument.ParseAsync(
            await firstPageResponse.Content.ReadAsStreamAsync(TestContext.Current.CancellationToken),
            cancellationToken: TestContext.Current.CancellationToken);
        firstPage.RootElement.GetProperty("page").GetInt32().Should().Be(1);
        firstPage.RootElement.GetProperty("pageSize").GetInt32().Should().Be(1);
        firstPage.RootElement.GetProperty("hasMore").GetBoolean().Should().Be(count > 1);
        var firstItems = firstPage.RootElement.GetProperty("items");
        firstItems.GetArrayLength().Should().Be(1);
        firstItems[0].GetRawText().Should().Be(payload[0].GetRawText());

        var nextPageResponse = await client.GetAsync(
            $"/api/v1/bff/mi/reports/{reportKey}/job/{jobId}?fileType=json&page=2&pageSize=1", TestContext.Current.CancellationToken);
        nextPageResponse.StatusCode.Should().Be(HttpStatusCode.OK);
        using var nextPage = await JsonDocument.ParseAsync(
            await nextPageResponse.Content.ReadAsStreamAsync(TestContext.Current.CancellationToken),
            cancellationToken: TestContext.Current.CancellationToken);
        nextPage.RootElement.GetProperty("page").GetInt32().Should().Be(2);
        nextPage.RootElement.GetProperty("pageSize").GetInt32().Should().Be(1);
        var nextItems = nextPage.RootElement.GetProperty("items");
        nextItems.GetArrayLength().Should().Be(count > 1 ? 1 : 0);
        nextPage.RootElement.GetProperty("hasMore").GetBoolean().Should().Be(count > 2);
        if (count > 1)
            nextItems[0].GetRawText().Should().Be(payload[1].GetRawText());
    }

    [Fact]
    public async Task GivenNegativePageSize_WhenJsonRequested_ReturnsBadRequest()
    {
        await using var factory = new MiBffWebApplicationFactory(useFakeAuth: true);
        using var client = factory.CreateClient();
        client.AddJwt();

        var objects = new Dictionary<string, byte[]>();
        WireUpS3(factory, objects);
        var jobId = await SeedCompletedJobAsync(factory);

        var response = await client.GetAsync(
            $"/api/v1/bff/mi/reports/{GetGbCattleDeathsQuery.ExpectedKey}/job/{jobId}?fileType=json&pageSize=-1",
            TestContext.Current.CancellationToken);

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task GivenJobAlreadyPublishedToReportsStorage_WhenXlsxRequestedAgain_SkipsReuploadButStillReturnsPresignedUrl()
    {
        await using var factory = new MiBffWebApplicationFactory(useFakeAuth: true);
        using var client = factory.CreateClient();
        client.AddJwt();

        var objects = new Dictionary<string, byte[]>();
        WireUpS3(factory, objects);

        var jobId = await SeedCompletedJobAsync(factory);
        var reportKey = GetGbCattleDeathsQuery.ExpectedKey;
        var endpoint = Endpoint(reportKey, jobId);

        var first = await client.GetAsync(endpoint, TestContext.Current.CancellationToken);
        first.StatusCode.Should().Be(HttpStatusCode.OK);

        var second = await client.GetAsync(endpoint, TestContext.Current.CancellationToken);
        second.StatusCode.Should().Be(HttpStatusCode.OK);

        var expectedKey = ExpectedKey(reportKey, jobId);

        factory.AmazonS3Mock.Verify(s => s.PutObjectAsync(
            It.Is<PutObjectRequest>(r => r.Key == expectedKey),
            It.IsAny<CancellationToken>()), Times.Once,
            "the second request should detect the existing object via HEAD and skip re-uploading");

        factory.AmazonS3Mock.Verify(s => s.GetPreSignedURL(
            It.Is<GetPreSignedUrlRequest>(r => r.Key == expectedKey)), Times.Exactly(2),
            "a fresh presigned URL should still be issued on every request");
    }

    private record RedirectResponseDto(string DownloadUrl, DateTimeOffset ExpiresAt);
}