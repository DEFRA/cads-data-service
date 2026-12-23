using Amazon.S3;
using Amazon.S3.Model;
using Cads.Cds.BuildingBlocks.Core.Exceptions;
using Cads.Cds.BuildingBlocks.Infrastructure.Storage.Factories;
using Cads.Cds.MiBff.Infrastructure.Storage.Clients;
using Cads.Cds.MiBff.Infrastructure.Storage.Configuration;
using Cads.Cds.MiBff.Infrastructure.Storage.Services;
using FluentAssertions;
using Moq;
using System.Net;

namespace Cads.Cds.MiBff.Infrastructure.Tests.Unit.Storage;

public class S3ReportFileStoreTests
{
    private const string BucketName = "defra-cads-reports-dev";
    private const string Key = "reports/gb_cattle_deaths/00000000-0000-0000-0000-000000000001/gb_cattle_deaths.json";
    private const string PresignedUrl = "https://reports.example.test/signed-url";

    private readonly Mock<IAmazonS3> _s3Mock = new();
    private readonly S3ClientFactory _factory = new();

    private byte[]? _uploadedBytes;
    private PutObjectRequest? _uploadedRequest;
    private GetPreSignedUrlRequest? _presignRequest;

    public S3ReportFileStoreTests()
    {
        _factory.RegisterMockClient<CadsMiReportStorageClient>(BucketName, healthCheckEnabled: false, _s3Mock.Object);

        _s3Mock
            .Setup(s => s.PutObjectAsync(It.IsAny<PutObjectRequest>(), It.IsAny<CancellationToken>()))
            .Callback((PutObjectRequest request, CancellationToken _) =>
            {
                _uploadedRequest = request;
                using var copy = new MemoryStream();
                request.InputStream.CopyTo(copy);
                _uploadedBytes = copy.ToArray();
            })
            .ReturnsAsync(new PutObjectResponse { HttpStatusCode = HttpStatusCode.OK });

        _s3Mock
            .Setup(s => s.GetPreSignedURL(It.IsAny<GetPreSignedUrlRequest>()))
            .Callback((GetPreSignedUrlRequest request) => _presignRequest = request)
            .Returns(PresignedUrl);
    }

    private S3ReportFileStore CreateSut(int expiryMinutes = 15) => new(
        _factory,
        new MiBffStorageConfiguration
        {
            CadsMiReports = new CadsMiReportsConfigurationDetails
            {
                BucketName = BucketName,
                PresignedUrlExpiryMinutes = expiryMinutes
            }
        });

    [Fact]
    public async Task DeleteAsync_DeletesFromReportsBucket()
    {
        _s3Mock.Setup(s => s.DeleteObjectAsync(It.IsAny<DeleteObjectRequest>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new DeleteObjectResponse { HttpStatusCode = HttpStatusCode.NoContent });

        await CreateSut().DeleteAsync(Key, TestContext.Current.CancellationToken);

        _s3Mock.Verify(s => s.DeleteObjectAsync(
            It.Is<DeleteObjectRequest>(r => r.BucketName == BucketName && r.Key == Key),
            TestContext.Current.CancellationToken), Times.Once);
    }

    [Fact]
    public async Task DeleteAsync_WhenS3Fails_PropagatesFailure()
    {
        _s3Mock.Setup(s => s.DeleteObjectAsync(It.IsAny<DeleteObjectRequest>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new AmazonS3Exception("access denied") { StatusCode = HttpStatusCode.Forbidden });

        var act = () => CreateSut().DeleteAsync(Key, TestContext.Current.CancellationToken);

        await act.Should().ThrowAsync<AmazonS3Exception>().WithMessage("access denied");
    }

    [Fact]
    public async Task ExistsAsync_WhenObjectFound_ReturnsTrue()
    {
        _s3Mock
            .Setup(s => s.GetObjectMetadataAsync(BucketName, Key, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new GetObjectMetadataResponse());

        var result = await CreateSut().ExistsAsync(Key, TestContext.Current.CancellationToken);

        result.Should().BeTrue();
    }

    [Fact]
    public async Task ExistsAsync_WhenObjectNotFound_ReturnsFalse()
    {
        _s3Mock
            .Setup(s => s.GetObjectMetadataAsync(BucketName, Key, It.IsAny<CancellationToken>()))
            .ThrowsAsync(new AmazonS3Exception("missing") { StatusCode = HttpStatusCode.NotFound });

        var result = await CreateSut().ExistsAsync(Key, TestContext.Current.CancellationToken);

        result.Should().BeFalse();
    }

    [Fact]
    public async Task ExistsAsync_WhenForbidden_ThrowsForbidden()
    {
        _s3Mock
            .Setup(s => s.GetObjectMetadataAsync(BucketName, Key, It.IsAny<CancellationToken>()))
            .ThrowsAsync(new AmazonS3Exception("denied") { StatusCode = HttpStatusCode.Forbidden });

        var act = () => CreateSut().ExistsAsync(Key, TestContext.Current.CancellationToken);

        await act.Should().ThrowAsync<ForbiddenException>().WithInnerException(typeof(AmazonS3Exception));
    }

    [Theory]
    [InlineData(HttpStatusCode.InternalServerError)]
    [InlineData(HttpStatusCode.ServiceUnavailable)]
    [InlineData(HttpStatusCode.TooManyRequests)]
    public async Task ExistsAsync_WhenS3FailsTransiently_ThrowsRetryable(HttpStatusCode statusCode)
    {
        _s3Mock
            .Setup(s => s.GetObjectMetadataAsync(BucketName, Key, It.IsAny<CancellationToken>()))
            .ThrowsAsync(new AmazonS3Exception("unavailable") { StatusCode = statusCode });

        var act = () => CreateSut().ExistsAsync(Key, TestContext.Current.CancellationToken);

        await act.Should().ThrowAsync<RetryableException>().WithInnerException(typeof(AmazonS3Exception));
    }

    [Fact]
    public async Task SaveAsync_UploadsPlainContentToReportsBucketUnderKey()
    {
        using var content = new MemoryStream("[{\"a\":1}]"u8.ToArray());

        await CreateSut().SaveAsync(Key, content, "application/json", TestContext.Current.CancellationToken);

        _uploadedRequest.Should().NotBeNull();
        _uploadedRequest!.BucketName.Should().Be(BucketName);
        _uploadedRequest.Key.Should().Be(Key);
        _uploadedRequest.ContentType.Should().Be("application/json");
        _uploadedRequest.Headers.ContentDisposition.Should().Be("attachment; filename=\"gb_cattle_deaths.json\"");
        _uploadedBytes.Should().Equal("[{\"a\":1}]"u8.ToArray());
    }

    [Fact]
    public async Task SaveAsync_OmitsEncryptionHeadersToUseBucketDefault()
    {
        await CreateSut().SaveAsync(Key, new MemoryStream([1]), "application/json", TestContext.Current.CancellationToken);

        _uploadedRequest.Should().NotBeNull();
        _uploadedRequest!.ServerSideEncryptionMethod.Should().BeNull();
        _uploadedRequest.ServerSideEncryptionKeyManagementServiceKeyId.Should().BeNull();
    }

    [Fact]
    public async Task SaveAsync_DoesNotCloseCallerStream()
    {
        using var content = new MemoryStream([1, 2, 3]);

        await CreateSut().SaveAsync(Key, content, "application/json", TestContext.Current.CancellationToken);

        content.CanRead.Should().BeTrue();
    }

    [Theory]
    [InlineData(HttpStatusCode.InternalServerError)]
    [InlineData(HttpStatusCode.ServiceUnavailable)]
    [InlineData(HttpStatusCode.TooManyRequests)]
    public async Task SaveAsync_WhenS3FailsTransiently_ThrowsRetryable(HttpStatusCode statusCode)
    {
        _s3Mock
            .Setup(s => s.PutObjectAsync(It.IsAny<PutObjectRequest>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new AmazonS3Exception("unavailable") { StatusCode = statusCode });

        var act = () => CreateSut().SaveAsync(Key, new MemoryStream([1]), "application/json", TestContext.Current.CancellationToken);

        await act.Should().ThrowAsync<RetryableException>().WithInnerException(typeof(AmazonS3Exception));
    }

    [Fact]
    public async Task SaveAsync_WhenForbidden_ReportsS3AndKmsPermissions()
    {
        var exception = new AmazonS3Exception("denied") { StatusCode = HttpStatusCode.Forbidden };
        _s3Mock
            .Setup(s => s.PutObjectAsync(It.IsAny<PutObjectRequest>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(exception);

        var act = () => CreateSut().SaveAsync(Key, new MemoryStream([1]), "application/json", TestContext.Current.CancellationToken);

        var result = await act.Should().ThrowAsync<ForbiddenException>();
        result.WithInnerException<AmazonS3Exception>().Which.Should().BeSameAs(exception);
        result.Which.Message.Should().Contain("s3:PutObject").And.Contain("kms:GenerateDataKey");
    }

    [Fact]
    public async Task GetAsync_DownloadsContentFromReportsBucket()
    {
        GetObjectRequest? capturedRequest = null;
        _s3Mock
            .Setup(s => s.GetObjectAsync(It.IsAny<GetObjectRequest>(), It.IsAny<CancellationToken>()))
            .Callback((GetObjectRequest request, CancellationToken _) => capturedRequest = request)
            .ReturnsAsync(new GetObjectResponse { ResponseStream = new MemoryStream("[{\"a\":1}]"u8.ToArray()) });

        await using var result = await CreateSut().GetAsync(Key, TestContext.Current.CancellationToken);

        using var buffer = new MemoryStream();
        await result.CopyToAsync(buffer, TestContext.Current.CancellationToken);

        capturedRequest.Should().NotBeNull();
        capturedRequest!.BucketName.Should().Be(BucketName);
        capturedRequest.Key.Should().Be(Key);
        buffer.ToArray().Should().Equal("[{\"a\":1}]"u8.ToArray());
    }

    [Fact]
    public async Task GetAsync_WhenObjectNotFound_ThrowsNotFound()
    {
        _s3Mock
            .Setup(s => s.GetObjectAsync(It.IsAny<GetObjectRequest>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new AmazonS3Exception("missing") { StatusCode = HttpStatusCode.NotFound });

        var act = () => CreateSut().GetAsync(Key, TestContext.Current.CancellationToken);

        await act.Should().ThrowAsync<NotFoundException>();
    }

    [Fact]
    public async Task GetAsync_WhenForbidden_ReportsS3AndKmsPermissions()
    {
        _s3Mock
            .Setup(s => s.GetObjectAsync(It.IsAny<GetObjectRequest>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new AmazonS3Exception("denied") { StatusCode = HttpStatusCode.Forbidden });

        var act = () => CreateSut().GetAsync(Key, TestContext.Current.CancellationToken);

        var result = await act.Should().ThrowAsync<ForbiddenException>();
        result.Which.Message.Should().Contain("s3:GetObject").And.Contain("kms:Decrypt");
    }

    [Theory]
    [InlineData(HttpStatusCode.InternalServerError)]
    [InlineData(HttpStatusCode.ServiceUnavailable)]
    [InlineData(HttpStatusCode.TooManyRequests)]
    public async Task GetAsync_WhenS3FailsTransiently_ThrowsRetryable(HttpStatusCode statusCode)
    {
        _s3Mock
            .Setup(s => s.GetObjectAsync(It.IsAny<GetObjectRequest>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new AmazonS3Exception("unavailable") { StatusCode = statusCode });

        var act = () => CreateSut().GetAsync(Key, TestContext.Current.CancellationToken);

        await act.Should().ThrowAsync<RetryableException>().WithInnerException(typeof(AmazonS3Exception));
    }

    [Fact]
    public void GetDownloadLink_ReturnsPresignedGetUrlForKey()
    {
        var result = CreateSut().GetDownloadLink(Key);

        result.Url.Should().Be(PresignedUrl);
        result.ExpiresAt.Should().BeCloseTo(DateTimeOffset.UtcNow.AddMinutes(15), TimeSpan.FromSeconds(5));
        _presignRequest.Should().NotBeNull();
        _presignRequest!.BucketName.Should().Be(BucketName);
        _presignRequest.Key.Should().Be(Key);
        _presignRequest.Verb.Should().Be(HttpVerb.GET);
        _presignRequest.Protocol.Should().Be(Protocol.HTTPS);
    }

    [Theory]
    [InlineData(30, 30)]
    [InlineData(0, 15)]
    public void GetDownloadLink_UsesConfiguredExpiryOrDefault(int configuredMinutes, int expectedMinutes)
    {
        var result = CreateSut(configuredMinutes).GetDownloadLink(Key);

        result.ExpiresAt.Should().BeCloseTo(DateTimeOffset.UtcNow.AddMinutes(expectedMinutes), TimeSpan.FromSeconds(5));
    }

    [Fact]
    public void GetDownloadLink_WhenPublicPresignClientRegistered_SignsWithPublicClient()
    {
        var publicS3Mock = RegisterPublicPresignClient("http://localhost:4566/public-signed");

        var result = CreateSut().GetDownloadLink(Key);

        result.Url.Should().Be("http://localhost:4566/public-signed");
        publicS3Mock.Verify(s => s.GetPreSignedURL(It.IsAny<GetPreSignedUrlRequest>()), Times.Once);
        _s3Mock.Verify(s => s.GetPreSignedURL(It.IsAny<GetPreSignedUrlRequest>()), Times.Never);
    }

    [Fact]
    public void GetInternalDownloadLink_WhenPublicPresignClientRegistered_SignsWithInternalClient()
    {
        var publicS3Mock = RegisterPublicPresignClient("http://localhost:4566/public-signed");

        var result = CreateSut().GetInternalDownloadLink(Key);

        result.Url.Should().Be(PresignedUrl);
        _s3Mock.Verify(s => s.GetPreSignedURL(It.IsAny<GetPreSignedUrlRequest>()), Times.Once);
        publicS3Mock.Verify(s => s.GetPreSignedURL(It.IsAny<GetPreSignedUrlRequest>()), Times.Never);
    }

    [Fact]
    public void GetInternalDownloadLink_WithoutPublicPresignClient_ReturnsPresignedGetUrlForKey()
    {
        var result = CreateSut().GetInternalDownloadLink(Key);

        result.Url.Should().Be(PresignedUrl);
        _presignRequest.Should().NotBeNull();
        _presignRequest!.Key.Should().Be(Key);
        _presignRequest.Verb.Should().Be(HttpVerb.GET);
    }

    private Mock<IAmazonS3> RegisterPublicPresignClient(string url)
    {
        var publicS3Mock = new Mock<IAmazonS3>();
        publicS3Mock
            .Setup(s => s.GetPreSignedURL(It.IsAny<GetPreSignedUrlRequest>()))
            .Returns(url);
        _factory.RegisterMockClient<CadsMiReportPresignStorageClient>(BucketName, healthCheckEnabled: false, publicS3Mock.Object);
        return publicS3Mock;
    }

    [Fact]
    public void GetDownloadLink_WhenClientServiceUrlIsHttp_PresignsWithHttpProtocol()
    {
        _s3Mock.SetupGet(s => s.Config).Returns(new AmazonS3Config { ServiceURL = "http://localhost:4566" });

        CreateSut().GetDownloadLink(Key);

        _presignRequest.Should().NotBeNull();
        _presignRequest!.Protocol.Should().Be(Protocol.HTTP);
    }
}