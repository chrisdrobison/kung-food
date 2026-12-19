using KungFood.Domain.Blobs;

namespace KungFood.Repositories;

/// <summary>What the blob store holds, read without any household's content: ids and sizes.</summary>
public interface IBlobInventory
{
    /// <summary>Every household blob in the store. A key that is not a household blob's is skipped.</summary>
    Task<IReadOnlyList<ListedBlob>> ListAsync(CancellationToken cancellationToken = default);

    /// <summary>The blob's size in bytes, or null when the household has no such blob.</summary>
    Task<long?> SizeOfAsync(
        Guid householdId,
        BlobId id,
        CancellationToken cancellationToken = default
    );
}
