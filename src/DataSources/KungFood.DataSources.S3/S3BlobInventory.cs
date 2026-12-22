using System.Net;
using Amazon.S3;
using Amazon.S3.Model;
using KungFood.DataSources.Blobs;
using KungFood.Domain.Blobs;
using KungFood.Repositories;

namespace KungFood.DataSources.S3;

internal sealed class S3BlobInventory(IAmazonS3 s3, BlobStoreOptions options) : IBlobInventory
{
    public async Task<IReadOnlyList<ListedBlob>> ListAsync(
        CancellationToken cancellationToken = default
    )
    {
        List<ListedBlob> listed = [];
        var request = new ListObjectsV2Request
        {
            BucketName = options.Bucket,
            Prefix = BlobKeys.Prefix,
        };

        ListObjectsV2Response page;
        do
        {
            page = await s3.ListObjectsV2Async(request, cancellationToken);
            foreach (var entry in page.S3Objects ?? [])
                if (BlobKeys.TryParse(entry.Key, out var household, out var id))
                    listed.Add(
                        new ListedBlob(
                            household,
                            id,
                            entry.Size ?? 0,
                            new DateTimeOffset(entry.LastModified!.Value, TimeSpan.Zero)
                        )
                    );
            request.ContinuationToken = page.NextContinuationToken;
        } while (page.IsTruncated == true);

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
            var metadata = await s3.GetObjectMetadataAsync(
                options.Bucket,
                BlobKeys.ComposeKey(householdId, id),
                cancellationToken
            );
            return metadata.ContentLength;
        }
        catch (AmazonS3Exception missing) when (missing.StatusCode == HttpStatusCode.NotFound)
        {
            return null;
        }
    }
}
