using Amazon.S3;
using Amazon.S3.Model;
using Cads.Cds.BuildingBlocks.Application.Encryption;
using Cads.Cds.BuildingBlocks.Application.Extensions;
using Cads.Cds.BuildingBlocks.Core.Text;
using Cads.Cds.BuildingBlocks.Core.Text.Models;
using Cads.Cds.BuildingBlocks.Infrastructure.Authentication.Configuration;
using Cads.Cds.BuildingBlocks.Infrastructure.Encryption.Configuration;
using Cads.Cds.BuildingBlocks.Infrastructure.Files.Helpers;
using Cads.Cds.BuildingBlocks.Infrastructure.Storage.Abstractions;
using Cads.Cds.BuildingBlocks.Infrastructure.Storage.Models;
using Cads.Cds.StorageBridge.Infrastructure.Storage.Clients;
using Cads.Cds.StorageBridge.Infrastructure.Storage.Configuration;
using Cads.Cds.StorageBridge.Infrastructure.Storage.Crypto;
using Cads.Cds.StorageBridge.Storage.Responses;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using System.Net;
using System.Security.Cryptography;

namespace Cads.Cds.StorageBridge.Storage.Endpoints;

public static class StorageManagementEndpoints
{
    public static IEndpointRouteBuilder MapStorageBridgeStorageManagementEndpoints(this IEndpointRouteBuilder app)
    {
        // Read-only by design: no put/delete routes are exposed.
        var s3 = app.MapGroup("/s3")
            .RequireAuthorization(AuthenticationConstants.AadS3AdminExecutePolicy)
            .WithTags("StorageManagement")
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status500InternalServerError);

        s3.MapGet("/buckets", ListBuckets)
            .Produces<List<StorageBucketResponse>>(StatusCodes.Status200OK);

        s3.MapGet("/buckets/{clientName}/objects", ListObjects)
            .Produces<StorageObjectListing>(StatusCodes.Status200OK);

        s3.MapGet("/buckets/{clientName}/search", SearchKeys)
            .Produces<StorageSearchResponse>(StatusCodes.Status200OK);

        s3.MapGet("/buckets/{clientName}/object", GetObject)
            .Produces<Stream>(StatusCodes.Status200OK)
            .ProducesProblem(StatusCodes.Status404NotFound);

        s3.MapGet("/buckets/{clientName}/object/rows", GetObjectRows)
            .Produces<RowSlice>(StatusCodes.Status200OK)
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status404NotFound);

        return app;
    }

    private static IResult ListBuckets(IServiceProvider services)
    {
        var buckets = new List<StorageBucketResponse>();

        AddBucket<CadsInternalClient>(services, buckets);
        AddBucket<CadsExternalClient>(services, buckets);

        return Results.Ok(buckets);
    }

    private static void AddBucket<T>(IServiceProvider services, List<StorageBucketResponse> buckets)
        where T : IStorageClient, new()
    {
        var manager = services.GetService<IStorageManager<T>>();

        if (manager is not null)
        {
            buckets.Add(new StorageBucketResponse(manager.ClientName, manager.BucketName));
        }
    }

    private static Task<IResult> ListObjects(
        string clientName,
        string? prefix,
        string? delimiter,
        int? maxKeys,
        string? continuationToken,
        string? pattern,
        string? patternMode,
        IServiceProvider services,
        CancellationToken cancellationToken) =>
        clientName switch
        {
            nameof(CadsInternalClient) => ListClientObjects<CadsInternalClient>(services, prefix, delimiter, maxKeys, continuationToken, pattern, patternMode, cancellationToken),
            nameof(CadsExternalClient) => ListClientObjects<CadsExternalClient>(services, prefix, delimiter, maxKeys, continuationToken, pattern, patternMode, cancellationToken),
            _ => Task.FromResult(UnknownClient(clientName))
        };

    private static async Task<IResult> ListClientObjects<T>(IServiceProvider services, string? prefix, string? delimiter, int? maxKeys, string? continuationToken, string? pattern, string? patternMode, CancellationToken cancellationToken)
        where T : IStorageClient, new()
    {
        Func<string, bool>? matches = null;

        if (!string.IsNullOrEmpty(pattern))
        {
            matches = StringPatternMatcher.Create(pattern, patternMode);

            if (matches is null)
            {
                return Results.BadRequest($"Invalid pattern '{pattern}' for mode '{patternMode ?? "contains"}'");
            }
        }

        var manager = services.GetRequiredService<IStorageManager<T>>();

        var listing = await manager.ListObjectsAsync(
            prefix ?? string.Empty,
            null,
            delimiter,
            maxKeys ?? 1000,
            continuationToken,
            cancellationToken);

        if (matches is not null)
        {
            var basePrefix = prefix ?? string.Empty;

            listing = listing with
            {
                Folders = [.. listing.Folders.Where(folder => matches(RelativeName(folder, basePrefix)))],
                Objects = [.. listing.Objects.Where(item => matches(RelativeName(item.Key, basePrefix)))]
            };
        }

        return Results.Ok(listing);
    }

    private static string RelativeName(string key, string prefix)
    {
        var relative = key.StartsWith(prefix, StringComparison.Ordinal) ? key[prefix.Length..] : key;

        return relative.TrimEnd('/');
    }

    private static Task<IResult> SearchKeys(
        string clientName,
        string pattern,
        string? prefix,
        IServiceProvider services,
        CancellationToken cancellationToken) =>
        clientName switch
        {
            nameof(CadsInternalClient) => SearchClientKeys<CadsInternalClient>(services, pattern, prefix, cancellationToken),
            nameof(CadsExternalClient) => SearchClientKeys<CadsExternalClient>(services, pattern, prefix, cancellationToken),
            _ => Task.FromResult(UnknownClient(clientName))
        };

    private static async Task<IResult> SearchClientKeys<T>(IServiceProvider services, string pattern, string? prefix, CancellationToken cancellationToken)
        where T : IStorageClient, new()
    {
        var manager = services.GetRequiredService<IStorageManager<T>>();

        var keys = await manager.SearchKeysAsync(pattern, prefix, cancellationToken);

        return Results.Ok(new StorageSearchResponse(keys));
    }

    private static Task<IResult> GetObject(
        string clientName,
        string key,
        IServiceProvider services,
        CancellationToken cancellationToken) =>
        clientName switch
        {
            nameof(CadsInternalClient) => GetInternalClientObject(services, key, cancellationToken),
            nameof(CadsExternalClient) => GetExternalClientObject(services, key, cancellationToken),
            _ => Task.FromResult(UnknownClient(clientName))
        };

    private static async Task<IResult> GetInternalClientObject(IServiceProvider services, string key, CancellationToken cancellationToken)
    {
        var manager = services.GetRequiredService<IStorageManager<CadsInternalClient>>();

        try
        {
            var response = await manager.GetObjectResponseAsync(key, cancellationToken);
            var contentType = response.Headers.ContentType ?? "application/octet-stream";
            var stream = await OpenInternalContentAsync(services, response, cancellationToken);

            return Results.Stream(stream, contentType);
        }
        catch (AmazonS3Exception e) when (e.StatusCode == HttpStatusCode.NotFound)
        {
            return Results.NotFound();
        }
    }

    // First bytes of a file encrypted by FileEncryptor; the header type is internal to the encryption project.
    private static readonly byte[] s_encryptedFileMagic = "CFE\0"u8.ToArray();

    /// <summary>
    /// The readable content of an internal object. Files stored before encryption of internal files
    /// was added are plain, so only a file that starts with the encrypted-file marker is decrypted.
    /// </summary>
    private static async Task<Stream> OpenInternalContentAsync(
        IServiceProvider services,
        GetObjectResponse response,
        CancellationToken cancellationToken)
    {
        var source = response.ResponseStream;

        if (!services.GetRequiredService<IOptions<EncryptionConfig>>().Value.StorageEncryptionEnabled)
        {
            return source;
        }

        // The storage stream cannot be rewound, so the peeked bytes are put back in front of it.
        var peeked = new byte[s_encryptedFileMagic.Length];
        var read = await source.ReadAtLeastAsync(peeked, peeked.Length, throwOnEndOfStream: false, cancellationToken);
        var content = new PrefixedStream(peeked.AsMemory(0, read).ToArray(), source);

        if (!peeked.AsSpan(0, read).SequenceEqual(s_encryptedFileMagic))
        {
            return content;
        }

        using (response)
        {
            return await services.GetRequiredService<IFileEncryptor>()
                .DecryptToStreamAsync(content, cancellationToken: cancellationToken);
        }
    }

    private static async Task<IResult> GetExternalClientObject(IServiceProvider services, string key, CancellationToken cancellationToken)
    {
        var manager = services.GetRequiredService<IStorageManager<CadsExternalClient>>();

        try
        {
            var response = await manager.GetObjectResponseAsync(key, cancellationToken);
            var (stream, contentType) = DecodeObjectStream(services, key, true, response);

            return Results.Stream(stream, contentType);
        }
        catch (AmazonS3Exception e) when (e.StatusCode == HttpStatusCode.NotFound)
        {
            return Results.NotFound();
        }
    }

    /// <summary>
    /// The object's readable stream — decrypted for external CTSM files, so
    /// callers always see plaintext content.
    /// </summary>
    private static (Stream Stream, string ContentType) DecodeObjectStream(
        IServiceProvider services,
        string key,
        bool decryptCtsm,
        GetObjectResponse response)
    {
        if (decryptCtsm && CtsmFilenameParser.TryParse(Path.GetFileName(key), out var ctsmFilename))
        {
            var salt = services.GetRequiredService<StorageBridgeStorageConfiguration>().StorageManager.Salt;
            var decryptor = AesCryptoTransform.CreateDecryptor(ctsmFilename!.DerivePassword(), salt);

            return (new CryptoStream(response.ResponseStream, decryptor, CryptoStreamMode.Read), "text/csv");
        }

        return (response.ResponseStream, response.Headers.ContentType ?? "application/octet-stream");
    }

    private const int MaxRowSliceCount = 1000;

    private static Task<IResult> GetObjectRows(
        string clientName,
        string key,
        int startRow,
        int rowCount,
        string delimiter,
        IServiceProvider services,
        CancellationToken cancellationToken) =>
        clientName switch
        {
            nameof(CadsInternalClient) => GetInternalClientObjectRows(services, key, startRow, rowCount, delimiter, cancellationToken),
            nameof(CadsExternalClient) => GetExternalClientObjectRows(services, key, decryptCtsm: true, startRow, rowCount, delimiter, cancellationToken),
            _ => Task.FromResult(UnknownClient(clientName))
        };

    private static async Task<IResult> GetInternalClientObjectRows(IServiceProvider services, string key, int startRow, int rowCount, string delimiter, CancellationToken cancellationToken)
    {
        var manager = services.GetRequiredService<IStorageManager<CadsInternalClient>>();

        try
        {
            ValidateRowSliceParameters(startRow, rowCount, delimiter);

            // Disposing before the body is drained aborts the storage download,
            // so completing the slice early stops pulling the rest of the object.
            using var response = await manager.GetObjectResponseAsync(key, cancellationToken);
            await using var stream = await OpenInternalContentAsync(services, response, cancellationToken);

            return Results.Ok(await DelimitedRowSliceReader.ReadAsync(stream, startRow, rowCount, delimiter, cancellationToken));
        }
        catch (AmazonS3Exception e) when (e.StatusCode == HttpStatusCode.NotFound)
        {
            return Results.NotFound();
        }
        catch (InvalidDataException e)
        {
            return Results.BadRequest(e.Message);
        }
        catch (Exception e)
        {
            return Results.BadRequest(e.Message);
        }
    }

    private static async Task<IResult> GetExternalClientObjectRows(IServiceProvider services, string key, bool decryptCtsm, int startRow, int rowCount, string delimiter, CancellationToken cancellationToken)
    {
        var manager = services.GetRequiredService<IStorageManager<CadsExternalClient>>();

        try
        {
            ValidateRowSliceParameters(startRow, rowCount, delimiter);

            // Disposing before the body is drained aborts the storage download,
            // so completing the slice early stops pulling the rest of the object.
            using var response = await manager.GetObjectResponseAsync(key, cancellationToken);
            var stream = DecodeObjectStream(services, key, decryptCtsm, response).Stream;

            return Results.Ok(await DelimitedRowSliceReader.ReadAsync(stream, startRow, rowCount, delimiter, cancellationToken));
        }
        catch (ArgumentException e)
        {
            return Results.BadRequest(e.Message);
        }
        catch (AmazonS3Exception e) when (e.StatusCode == HttpStatusCode.NotFound)
        {
            return Results.NotFound();
        }
        catch (InvalidDataException e)
        {
            return Results.BadRequest(e.Message);
        }
    }

    private static void ValidateRowSliceParameters(int startRow, int rowCount, string delimiter)
    {
        if (startRow < 1)
        {
            throw new ArgumentException("startRow must be 1 or greater", nameof(startRow));
        }
        if (rowCount < 1 || rowCount > MaxRowSliceCount)
        {
            throw new ArgumentException($"rowCount must be between 1 and {MaxRowSliceCount}", nameof(rowCount));
        }
        if (string.IsNullOrEmpty(delimiter))
        {
            throw new ArgumentException("delimiter is required", nameof(delimiter));
        }
    }

    private static IResult UnknownClient(string clientName) =>
        Results.NotFound($"No storage client named '{clientName}' is available");
}