using System.Net;
using Amazon.S3;
using Amazon.S3.Model;
using KungFood.DataSources.Blobs;
using KungFood.Domain.Blobs;
using KungFood.Repositories;

namespace KungFood.DataSources.S3;

/// <summary>Household blobs in one bucket. The store composes every key from the household and the id it issues.</summary>
internal sealed class S3BlobStore(IAmazonS3 s3, BlobStoreOptions options) : IBlobStore
{
    public async Task<BlobId> StoreAsync(
        Guid householdId,
        Blob blob,
        CancellationToken cancellationToken = default
    )
    {
        var id = new BlobId(Guid.CreateVersion7());

        await s3.PutObjectAsync(
            new PutObjectRequest
            {
                BucketName = options.Bucket,
                Key = BlobKeys.For(householdId, id),
                InputStream = new MemoryStream(blob.Content),
                ContentType = blob.ContentType,
                // Cloudflare R2 refuses an upload signed in chunks.
                UseChunkEncoding = false,
            },
            cancellationToken
        );

        return id;
    }

    public async Task<Blob?> ReadAsync(
        Guid householdId,
        BlobId id,
        CancellationToken cancellationToken = default
    )
    {
        try
        {
            using var response = await s3.GetObjectAsync(
                options.Bucket,
                BlobKeys.For(householdId, id),
                cancellationToken
            );
            return new Blob(
                await ContentOf(response, cancellationToken),
                response.Headers.ContentType
            );
        }
        catch (AmazonS3Exception missing) when (missing.StatusCode == HttpStatusCode.NotFound)
        {
            return null;
        }
    }

    public async Task<bool> RemoveAsync(
        Guid householdId,
        BlobId id,
        CancellationToken cancellationToken = default
    )
    {
        var key = BlobKeys.For(householdId, id);

        try
        {
            await s3.GetObjectMetadataAsync(options.Bucket, key, cancellationToken);
        }
        catch (AmazonS3Exception missing) when (missing.StatusCode == HttpStatusCode.NotFound)
        {
            return false;
        }

        await s3.DeleteObjectAsync(options.Bucket, key, cancellationToken);
        return true;
    }

    private static async Task<byte[]> ContentOf(
        GetObjectResponse response,
        CancellationToken cancellationToken
    )
    {
        if (response.ContentLength > 0)
        {
            var content = new byte[response.ContentLength];
            await response.ResponseStream.ReadExactlyAsync(content, cancellationToken);
            return content;
        }

        using var download = new PooledDownload();
        await response.ResponseStream.CopyToAsync(download, cancellationToken);
        return download.ToArray();
    }

    /// <summary>Throws unless the bucket exists and these credentials can see it. Never creates it.</summary>
    public Task EnsureReachableAsync(CancellationToken cancellationToken) =>
        s3.GetBucketLocationAsync(options.Bucket, cancellationToken);
}
