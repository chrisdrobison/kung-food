using KungFood.Domain.Blobs;

namespace KungFood.Domain.Storage;

/// <summary>A difference between the bucket and the ledger. Bytes is the object's size, or the row's when the object is gone.</summary>
public sealed record StorageFinding(
    Guid HouseholdId,
    BlobId Blob,
    StorageFindingKind Kind,
    long Bytes
);
