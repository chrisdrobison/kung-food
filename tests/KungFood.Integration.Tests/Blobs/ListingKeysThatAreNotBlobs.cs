using Amazon.S3;
using KungFood.Domain.Blobs;
using KungFood.Repositories;
using Microsoft.Extensions.DependencyInjection;

namespace KungFood.Integration.Tests.Blobs;

public class ListingKeysThatAreNotBlobs
{
    [ClassDataSource<RunningSystem>(Shared = SharedType.PerTestSession)]
    public required RunningSystem System { get; init; }

    [Test]
    public async Task A_key_that_is_not_a_household_blob_s_is_skipped_and_the_rest_are_listed()
    {
        var services = S3BlobStoreHosts.CreateHost(System, "blobs").Services;
        var household = Guid.NewGuid();
        var id = await services
            .GetRequiredService<IBlobStore>()
            .StoreAsync(household, new Blob([1, 2, 3], "image/jpeg"));
        var s3 = services.GetRequiredService<IAmazonS3>();
        foreach (
            var key in new[]
            {
                "households/not-a-guid/blobs/" + Guid.NewGuid().ToString("N"),
                $"households/{household:N}/blobs/not-a-guid",
                $"households/{household:N}/elsewhere/{Guid.NewGuid():N}",
                $"households/{household:N}/blobs/{Guid.NewGuid()}",
                $"households/{household:N}/blobs/{Guid.NewGuid():N}/more",
                $"households/{household:N}",
            }
        )
            await s3.PutObjectAsync(
                new Amazon.S3.Model.PutObjectRequest
                {
                    BucketName = "blobs",
                    Key = key,
                    ContentBody = "x",
                    UseChunkEncoding = false,
                }
            );

        var listed = await services.GetRequiredService<IBlobInventory>().ListAsync();

        await Assert
            .That(listed.Where(b => b.HouseholdId == household).Select(b => b.Blob))
            .IsEquivalentTo([id]);
    }
}
