using System.Net;
using Google;
using Google.Cloud.Storage.V1;
using KungFood.DataSources.Blobs;
using KungFood.Domain.Blobs;
using KungFood.Repositories;

namespace KungFood.DataSources.GoogleCloudStorage;

/// <summary>Household blobs in one Cloud Storage bucket. The store composes every key from the household and the id it issues.</summary>
internal sealed class GoogleCloudStorageBlobStore(StorageClient storage, BlobStoreOptions options)
    : IBlobStore
{
    public async Task<BlobId> StoreAsync(
        Guid householdId,
        Blob blob,
        CancellationToken cancellationToken = default
    )
    {
        var id = new BlobId(Guid.CreateVersion7());

        await storage.UploadObjectAsync(
            options.Bucket,
            BlobKeys.ComposeKey(householdId, id),
            blob.ContentType,
            new MemoryStream(blob.Content),
            cancellationToken: cancellationToken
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
            using var download = new PooledDownloadStream();
            var downloaded = await storage.DownloadObjectAsync(
                options.Bucket,
                BlobKeys.ComposeKey(householdId, id),
                download,
                cancellationToken: cancellationToken
            );

            return new Blob(download.ToArray(), downloaded.ContentType);
        }
        catch (GoogleApiException missing) when (missing.HttpStatusCode == HttpStatusCode.NotFound)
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
        try
        {
            await storage.DeleteObjectAsync(
                options.Bucket,
                BlobKeys.ComposeKey(householdId, id),
                cancellationToken: cancellationToken
            );
            return true;
        }
        catch (GoogleApiException missing) when (missing.HttpStatusCode == HttpStatusCode.NotFound)
        {
            return false;
        }
    }

    public async Task RemoveAllAsync(
        Guid householdId,
        CancellationToken cancellationToken = default
    )
    {
        var listing = storage.ListObjectsAsync(
            options.Bucket,
            BlobKeys.GetHouseholdPrefix(householdId)
        );
        await foreach (var stored in listing.WithCancellation(cancellationToken))
            try
            {
                await storage.DeleteObjectAsync(
                    options.Bucket,
                    stored.Name,
                    cancellationToken: cancellationToken
                );
            }
            catch (GoogleApiException gone) when (gone.HttpStatusCode == HttpStatusCode.NotFound)
            { }
    }

    /// <summary>Throws unless the bucket exists and these credentials can list it. Never creates it.</summary>
    public async Task EnsureReachableAsync(CancellationToken cancellationToken)
    {
        var listing = storage.ListObjectsAsync(
            options.Bucket,
            BlobKeys.Prefix,
            new ListObjectsOptions { PageSize = 1 }
        );
        await listing.ReadPageAsync(1, cancellationToken);
    }
}
