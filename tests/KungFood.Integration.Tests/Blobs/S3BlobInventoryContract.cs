using KungFood.Repositories;
using KungFood.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace KungFood.Integration.Tests.Blobs;

[InheritsTests]
public sealed class S3BlobInventoryContract : BlobInventoryContract
{
    [ClassDataSource<RunningSystem>(Shared = SharedType.PerTestSession)]
    public required RunningSystem System { get; init; }

    protected override IBlobStore CreateStore() =>
        RunningBlobStore.Host(System, "blobs").Services.GetRequiredService<IBlobStore>();

    protected override IBlobInventory CreateInventory() =>
        RunningBlobStore.Host(System, "blobs").Services.GetRequiredService<IBlobInventory>();
}
