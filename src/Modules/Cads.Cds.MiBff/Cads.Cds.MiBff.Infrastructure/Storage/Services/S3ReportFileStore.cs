using Amazon.S3;
using Amazon.S3.Model;
using Cads.Cds.BuildingBlocks.Core.Exceptions;
using Cads.Cds.BuildingBlocks.Infrastructure.Storage.Abstractions;
using Cads.Cds.MiBff.Application.Reports.Storage;
using Cads.Cds.MiBff.Infrastructure.Storage.Clients;
using Cads.Cds.MiBff.Infrastructure.Storage.Configuration;
using System.Net;

namespace Cads.Cds.MiBff.Infrastructure.Storage.Services;

/// <summary>
/// Stores generated reports in the CadsMiReports bucket. Encryption headers are omitted so the
/// bucket's default SSE-KMS configuration applies.
/// </summary>
public class S3ReportFileStore(IS3ClientFactory s3ClientFactory, MiBffStorageConfiguration storageConfig) : IReportFileStore
{
    private const int DefaultExpiryMinutes = 15;

    public async Task<bool> ExistsAsync(string key, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(key);

        var client = s3ClientFactory.GetClientInfo<CadsMiReportStorageClient>();

        try
        {
            await client.Client.GetObjectMetadataAsync(client.BucketName, key, cancellationToken);
            return true;
        }
        catch (AmazonS3Exception ex) when (ex.StatusCode == HttpStatusCode.NotFound)
        {
            return false;
        }
        catch (AmazonS3Exception ex) when (ex.StatusCode == HttpStatusCode.Forbidden)
        {
            throw new ForbiddenException(
                $"Access denied checking for report at {key}. Verify IAM/bucket policy permissions for s3:GetObject.", ex);
        }
        catch (AmazonS3Exception ex) when (IsTransient(ex))
        {
            throw new RetryableException($"Transient failure checking for report at {key}.", ex);
        }
    }

    public async Task SaveAsync(string key, Stream content, string contentType, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(key);
        ArgumentNullException.ThrowIfNull(content);
        ArgumentException.ThrowIfNullOrWhiteSpace(contentType);

        var client = s3ClientFactory.GetClientInfo<CadsMiReportStorageClient>();

        var request = new PutObjectRequest
        {
            BucketName = client.BucketName,
            Key = key,
            InputStream = content,
            AutoCloseStream = false,
            ContentType = contentType
        };

        request.Headers.ContentDisposition = $"attachment; filename=\"{Path.GetFileName(key)}\"";

        try
        {
            await client.Client.PutObjectAsync(request, cancellationToken);
        }
        catch (AmazonS3Exception ex) when (ex.StatusCode == HttpStatusCode.Forbidden)
        {
            throw new ForbiddenException(
                $"Access denied storing report at {key}. Verify IAM/bucket policy permissions for s3:PutObject" +
                " and, if the bucket uses SSE-KMS, kms:GenerateDataKey on its KMS key.", ex);
        }
        catch (AmazonS3Exception ex) when (IsTransient(ex))
        {
            throw new RetryableException($"Transient failure storing report at {key}.", ex);
        }
    }

    public async Task<Stream> GetAsync(string key, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(key);

        var client = s3ClientFactory.GetClientInfo<CadsMiReportStorageClient>();

        try
        {
            using var response = await client.Client.GetObjectAsync(new GetObjectRequest
            {
                BucketName = client.BucketName,
                Key = key
            }, cancellationToken);

            var content = new MemoryStream();
            await response.ResponseStream.CopyToAsync(content, cancellationToken);
            content.Position = 0;
            return content;
        }
        catch (AmazonS3Exception ex) when (ex.StatusCode == HttpStatusCode.NotFound)
        {
            throw new NotFoundException("CadsMiReports file", key);
        }
        catch (AmazonS3Exception ex) when (ex.StatusCode == HttpStatusCode.Forbidden)
        {
            throw new ForbiddenException(
                $"Access denied reading report at {key}. Verify IAM/bucket policy permissions for s3:GetObject" +
                " and, if the bucket uses SSE-KMS, kms:Decrypt on its KMS key.", ex);
        }
        catch (AmazonS3Exception ex) when (IsTransient(ex))
        {
            throw new RetryableException($"Transient failure reading report at {key}.", ex);
        }
    }

    public async Task DeleteAsync(string key, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(key);

        var client = s3ClientFactory.GetClientInfo<CadsMiReportStorageClient>();

        await client.Client.DeleteObjectAsync(new DeleteObjectRequest
        {
            BucketName = client.BucketName,
            Key = key
        }, cancellationToken);
    }

    public ReportDownloadLink GetDownloadLink(string key) =>
        CreateDownloadLink(key, useBrowserEndpoint: true);

    public ReportDownloadLink GetInternalDownloadLink(string key) =>
        CreateDownloadLink(key, useBrowserEndpoint: false);

    private ReportDownloadLink CreateDownloadLink(string key, bool useBrowserEndpoint)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(key);

        var client = s3ClientFactory.GetClientInfo<CadsMiReportStorageClient>();

        // For browser callers, sign against the public endpoint when one is configured (e.g. LocalStack
        // reached from the host), so the URL is resolvable by the caller rather than only from inside the
        // container network. Server-side callers inside that network can't reach the public endpoint
        // (localhost is their own container), so they get a link signed against the internal endpoint.
        var presignClient = useBrowserEndpoint
            && s3ClientFactory.HasStorageClient(nameof(CadsMiReportPresignStorageClient))
            ? s3ClientFactory.GetClient<CadsMiReportPresignStorageClient>()
            : client.Client;

        var expiryMinutes = storageConfig.CadsMiReports.PresignedUrlExpiryMinutes > 0
            ? storageConfig.CadsMiReports.PresignedUrlExpiryMinutes
            : DefaultExpiryMinutes;

        var expiresAt = DateTimeOffset.UtcNow.AddMinutes(expiryMinutes);

        // GetPreSignedURL defaults to HTTPS regardless of the client's configured ServiceURL,
        // which breaks against LocalStack (and any other plain-HTTP endpoint override) since the
        // resulting URL can't complete a TLS handshake. Derive the protocol from the configured
        // endpoint instead, so real AWS (ServiceURL unset) still defaults to HTTPS.
        var protocol = presignClient.Config?.ServiceURL?.StartsWith("http://", StringComparison.OrdinalIgnoreCase) == true
            ? Protocol.HTTP
            : Protocol.HTTPS;

        try
        {
            var url = presignClient.GetPreSignedURL(new GetPreSignedUrlRequest
            {
                BucketName = client.BucketName,
                Key = key,
                Verb = HttpVerb.GET,
                Expires = expiresAt.UtcDateTime,
                Protocol = protocol
            });

            return new ReportDownloadLink(url, expiresAt);
        }
        catch (AmazonS3Exception ex) when (ex.StatusCode == HttpStatusCode.Forbidden)
        {
            // GetPreSignedURL is computed locally (no network call), so S3 itself can't return a
            // 403 here. This guards against any credential-resolution failure surfaced as a
            // Forbidden AmazonS3Exception so it isn't mistaken for a transient issue by callers.
            throw new ForbiddenException(
                $"Access denied generating a pre-signed download URL for {key}. Verify IAM/bucket policy permissions for s3:GetObject.", ex);
        }
    }

    private static bool IsTransient(AmazonS3Exception ex) =>
        ex.StatusCode is >= HttpStatusCode.InternalServerError or HttpStatusCode.TooManyRequests;
}