using System.Net;
using Amazon.S3;
using Amazon.S3.Model;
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
                Key = KeyFor(householdId, id),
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
                KeyFor(householdId, id),
                cancellationToken
            );
            using var buffer = new MemoryStream();
            await response.ResponseStream.CopyToAsync(buffer, cancellationToken);

            return new Blob(buffer.ToArray(), response.Headers.ContentType);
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
        var key = KeyFor(householdId, id);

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

    /// <summary>Throws unless the bucket exists and these credentials can see it. Never creates it.</summary>
    public Task EnsureReachableAsync(CancellationToken cancellationToken) =>
        s3.GetBucketLocationAsync(options.Bucket, cancellationToken);

    private static string KeyFor(Guid householdId, BlobId id) =>
        $"households/{householdId:N}/blobs/{id.Value:N}";
}
