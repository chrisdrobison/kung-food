using System.Net;
using Google;
using Google.Cloud.Storage.V1;
using KungFood.DataSources.Blobs;
using KungFood.Domain.Blobs;
using KungFood.Repositories;

namespace KungFood.DataSources.GoogleCloudStorage;

internal sealed class GoogleCloudStorageBlobInventory(
    StorageClient storage,
    BlobStoreOptions options
) : IBlobInventory
{
    public async Task<IReadOnlyList<ListedBlob>> ListAsync(
        CancellationToken cancellationToken = default
    )
    {
        List<ListedBlob> listed = [];

        await foreach (
            var entry in storage
                .ListObjectsAsync(options.Bucket, BlobKeys.Prefix)
                .WithCancellation(cancellationToken)
        )
            if (BlobKeys.TryParse(entry.Name, out var household, out var id))
                listed.Add(
                    new ListedBlob(
                        household,
                        id,
                        (long)(entry.Size ?? 0),
                        entry.UpdatedDateTimeOffset!.Value
                    )
                );

        return listed;
    }

    public async Task<long?> SizeOfAsync(
        Guid householdId,
        BlobId id,
        CancellationToken cancellationToken = default
    )
    {
        try
        {
            var entry = await storage.GetObjectAsync(
                options.Bucket,
                BlobKeys.ComposeKey(householdId, id),
                cancellationToken: cancellationToken
            );
            return (long)(entry.Size ?? 0);
        }
        catch (GoogleApiException missing) when (missing.HttpStatusCode == HttpStatusCode.NotFound)
        {
            return null;
        }
    }
}
