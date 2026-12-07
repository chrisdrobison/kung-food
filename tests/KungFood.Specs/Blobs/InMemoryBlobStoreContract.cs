using KungFood.Repositories;
using KungFood.Testing;

namespace KungFood.Specs.Blobs;

[InheritsTests]
public sealed class InMemoryBlobStoreContract : BlobStoreContract
{
    protected override IBlobStore CreateStore() => new InMemoryBlobStore();
}
