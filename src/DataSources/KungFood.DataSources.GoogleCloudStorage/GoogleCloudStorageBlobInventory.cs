using System.Globalization;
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
                    new ListedBlob(household, id, (long)(entry.Size ?? 0), LastModifiedOf(entry))
                );

        return listed;
    }

    // The client's own parser refuses the six fractional digits fake-gcs-server writes.
    private static DateTimeOffset LastModifiedOf(Google.Apis.Storage.v1.Data.Object entry) =>
        DateTimeOffset.TryParse(
            entry.UpdatedRaw,
            CultureInfo.InvariantCulture,
            DateTimeStyles.AssumeUniversal,
            out var updated
        )
            ? updated
            : DateTimeOffset.UnixEpoch;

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
                BlobKeys.For(householdId, id),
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
