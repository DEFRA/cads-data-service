using Amazon;
using Amazon.S3;
using Amazon.S3.Model;
using Cads.Cds.BuildingBlocks.Core.Exceptions;
using Cads.Cds.BuildingBlocks.Infrastructure.Storage.Factories;
using Cads.Cds.MiBff.Application.Reports.Storage;
using Cads.Cds.MiBff.Infrastructure.Storage.Clients;
using Cads.Cds.MiBff.Infrastructure.Storage.Configuration;
using Cads.Cds.MiBff.Infrastructure.Storage.Services;
using FluentAssertions;
using Moq;
using System.Net;

namespace Cads.Cds.MiBff.Infrastructure.Tests.Unit.Storage;

public class CadsMiReportPublisherTests
{
    private const string BucketName = "defra-cads-reports-dev";
    private const string ReportKey = "gbcattledeaths";
    private const string ExpectedKey = $"reports/{ReportKey}/00000000-0000-0000-0000-000000000001/{ReportKey}.xlsx";
    private const string PresignedUrl = "https://reports.example.test/signed-url";

    private static readonly Guid JobId = Guid.Parse("00000000-0000-0000-0000-000000000001");

    private readonly Mock<IAmazonS3> _s3Mock = new();
    private readonly S3ClientFactory _factory = new();

    private GetPreSignedUrlRequest? _presignRequest;
    private PutObjectRequest? _uploadedRequest;

    public CadsMiReportPublisherTests()
    {
        _factory.RegisterMockClient<CadsMiReportStorageClient>(BucketName, healthCheckEnabled: false, _s3Mock.Object);

        _s3Mock
            .Setup(s => s.PutObjectAsync(It.IsAny<PutObjectRequest>(), It.IsAny<CancellationToken>()))
            .Callback((PutObjectRequest request, CancellationToken _) => _uploadedRequest = request)
            .ReturnsAsync(new PutObjectResponse { HttpStatusCode = HttpStatusCode.OK });

        _s3Mock
            .Setup(s => s.GetPreSignedURL(It.IsAny<GetPreSignedUrlRequest>()))
            .Callback((GetPreSignedUrlRequest request) => _presignRequest = request)
            .Returns(PresignedUrl);
    }

    private CadsMiReportPublisher CreateSut(int expiryMinutes = 15) => new(
        _factory,
        new MiBffStorageConfiguration
        {
            CadsMiReports = new CadsMiReportsConfigurationDetails
            {
                BucketName = BucketName,
                PresignedUrlExpiryMinutes = expiryMinutes
            }
        });

    private void SeedHeadNotFound() =>
        _s3Mock
            .Setup(s => s.GetObjectMetadataAsync(BucketName, ExpectedKey, It.IsAny<CancellationToken>()))
            .ThrowsAsync(new AmazonS3Exception("missing") { StatusCode = HttpStatusCode.NotFound });

    private void SeedHeadFound() =>
        _s3Mock
            .Setup(s => s.GetObjectMetadataAsync(BucketName, ExpectedKey, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new GetObjectMetadataResponse());

    [Fact]
    public async Task DeleteXlsxAsync_UsesSameBucketAndKeyAsPublicationWithoutHeadRequest()
    {
        _s3Mock.Setup(s => s.DeleteObjectAsync(It.IsAny<DeleteObjectRequest>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new DeleteObjectResponse { HttpStatusCode = HttpStatusCode.NoContent });

        await CreateSut().DeleteXlsxAsync(ReportKey, JobId, TestContext.Current.CancellationToken);

        _s3Mock.Verify(s => s.DeleteObjectAsync(
            It.Is<DeleteObjectRequest>(r => r.BucketName == BucketName && r.Key == ExpectedKey),
            TestContext.Current.CancellationToken), Times.Once);
        _s3Mock.Verify(s => s.GetObjectMetadataAsync(
            It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task DeleteXlsxAsync_WhenS3Fails_PropagatesFailure()
    {
        _s3Mock.Setup(s => s.DeleteObjectAsync(It.IsAny<DeleteObjectRequest>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new AmazonS3Exception("access denied") { StatusCode = HttpStatusCode.Forbidden });

        var act = () => CreateSut().DeleteXlsxAsync(ReportKey, JobId, TestContext.Current.CancellationToken);

        await act.Should().ThrowAsync<AmazonS3Exception>().WithMessage("access denied");
    }

    [Fact]
    public async Task PublishXlsxAsync_WhenObjectDoesNotExist_UploadsAndReturnsPresignedUrl()
    {
        SeedHeadNotFound();

        var result = await CreateSut().PublishXlsxAsync(
            ReportKey, JobId, new MemoryStream([1, 2, 3]), TestContext.Current.CancellationToken);

        result.Url.Should().Be(PresignedUrl);
        result.ExpiresAt.Should().BeCloseTo(DateTimeOffset.UtcNow.AddMinutes(15), TimeSpan.FromSeconds(5));

        _uploadedRequest.Should().NotBeNull();
        _uploadedRequest!.BucketName.Should().Be(BucketName);
        _uploadedRequest.Key.Should().Be(ExpectedKey);
        _uploadedRequest.ContentType.Should().Be("application/vnd.openxmlformats-officedocument.spreadsheetml.sheet");
        _uploadedRequest.Headers.ContentDisposition.Should().Be($"attachment; filename=\"{ReportKey}.xlsx\"");

        _presignRequest.Should().NotBeNull();
        _presignRequest!.BucketName.Should().Be(BucketName);
        _presignRequest.Key.Should().Be(ExpectedKey);
        _presignRequest.Verb.Should().Be(HttpVerb.GET);
    }

    [Fact]
    public async Task PublishXlsxAsync_WhenObjectAlreadyExists_SkipsUploadAndReturnsPresignedUrl()
    {
        SeedHeadFound();

        var result = await CreateSut().PublishXlsxAsync(
            ReportKey, JobId, new MemoryStream([1, 2, 3]), TestContext.Current.CancellationToken);

        result.Url.Should().Be(PresignedUrl);
        _s3Mock.Verify(s => s.PutObjectAsync(It.IsAny<PutObjectRequest>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task PublishXlsxAsync_OmitsEncryptionHeadersToUseBucketDefault()
    {
        SeedHeadNotFound();

        await CreateSut().PublishXlsxAsync(
            ReportKey, JobId, new MemoryStream([1, 2, 3]), TestContext.Current.CancellationToken);

        _uploadedRequest.Should().NotBeNull();
        _uploadedRequest!.ServerSideEncryptionMethod.Should().BeNull();
        _uploadedRequest.ServerSideEncryptionKeyManagementServiceKeyId.Should().BeNull();
    }

    [Fact]
    public async Task PublishXlsxAsync_WhenUploadForbidden_ReportsS3AndKmsPermissions()
    {
        SeedHeadNotFound();
        var exception = new AmazonS3Exception("denied") { StatusCode = HttpStatusCode.Forbidden };
        _s3Mock
            .Setup(s => s.PutObjectAsync(It.IsAny<PutObjectRequest>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(exception);

        var act = () => CreateSut().PublishXlsxAsync(
            ReportKey, JobId, new MemoryStream([1, 2, 3]), TestContext.Current.CancellationToken);

        var result = await act.Should().ThrowAsync<ForbiddenException>();
        result.WithInnerException<AmazonS3Exception>()
            .Which.Should().BeSameAs(exception);
        result.Which.Message.Should().Contain("s3:PutObject").And.Contain("kms:GenerateDataKey");
    }

    [Fact]
    public async Task PublishXlsxAsync_UsesConfiguredExpiryMinutes()
    {
        SeedHeadNotFound();

        var result = await CreateSut(expiryMinutes: 30).PublishXlsxAsync(
            ReportKey, JobId, new MemoryStream([1, 2, 3]), TestContext.Current.CancellationToken);

        result.ExpiresAt.Should().BeCloseTo(DateTimeOffset.UtcNow.AddMinutes(30), TimeSpan.FromSeconds(5));
    }

    [Theory]
    [InlineData(HttpStatusCode.InternalServerError)]
    [InlineData(HttpStatusCode.ServiceUnavailable)]
    [InlineData(HttpStatusCode.TooManyRequests)]
    public async Task PublishXlsxAsync_WhenHeadCheckFailsTransiently_ThrowsRetryable(HttpStatusCode statusCode)
    {
        _s3Mock
            .Setup(s => s.GetObjectMetadataAsync(BucketName, ExpectedKey, It.IsAny<CancellationToken>()))
            .ThrowsAsync(new AmazonS3Exception("unavailable") { StatusCode = statusCode });

        var act = () => CreateSut().PublishXlsxAsync(
            ReportKey, JobId, new MemoryStream([1, 2, 3]), TestContext.Current.CancellationToken);

        await act.Should().ThrowAsync<RetryableException>().WithInnerException(typeof(AmazonS3Exception));
    }

    [Theory]
    [InlineData(HttpStatusCode.InternalServerError)]
    [InlineData(HttpStatusCode.ServiceUnavailable)]
    [InlineData(HttpStatusCode.TooManyRequests)]
    public async Task PublishXlsxAsync_WhenUploadFailsTransiently_ThrowsRetryable(HttpStatusCode statusCode)
    {
        SeedHeadNotFound();
        _s3Mock
            .Setup(s => s.PutObjectAsync(It.IsAny<PutObjectRequest>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new AmazonS3Exception("unavailable") { StatusCode = statusCode });

        var act = () => CreateSut().PublishXlsxAsync(
            ReportKey, JobId, new MemoryStream([1, 2, 3]), TestContext.Current.CancellationToken);

        await act.Should().ThrowAsync<RetryableException>().WithInnerException(typeof(AmazonS3Exception));
    }

    [Fact]
    public async Task PublishXlsxAsync_WhenClientServiceUrlIsHttp_PresignsWithHttpProtocol()
    {
        _s3Mock.SetupGet(s => s.Config).Returns(new AmazonS3Config { ServiceURL = "http://localhost:4566" });
        SeedHeadFound();

        await CreateSut().PublishXlsxAsync(ReportKey, JobId, new MemoryStream([1, 2, 3]), TestContext.Current.CancellationToken);

        _presignRequest.Should().NotBeNull();
        _presignRequest!.Protocol.Should().Be(Protocol.HTTP);
    }

    [Fact]
    public async Task PublishXlsxAsync_WhenPublicServiceUrlSet_PresignsAgainstPublicUrl()
    {
        var presignMock = new Mock<IAmazonS3>();
        presignMock.SetupGet(s => s.Config).Returns(new AmazonS3Config { ServiceURL = "http://localhost:4566" });
        presignMock.Setup(s => s.GetPreSignedURL(It.IsAny<GetPreSignedUrlRequest>()))
            .Returns("http://localhost:4566/signed");
        _factory.RegisterMockClient<CadsMiReportPresignStorageClient>(BucketName, false, presignMock.Object);
        SeedHeadFound();

        var link = await CreateSut().PublishXlsxAsync(
            ReportKey, JobId, new MemoryStream([1, 2, 3]), TestContext.Current.CancellationToken);

        link.Url.Should().Be("http://localhost:4566/signed");
        _s3Mock.Verify(s => s.GetPreSignedURL(It.IsAny<GetPreSignedUrlRequest>()), Times.Never);
    }
}