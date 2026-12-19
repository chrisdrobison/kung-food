using KungFood.Domain.Blobs;

namespace KungFood.Domain.Storage;

/// <summary>One line of a household's storage ledger: a blob, its exact size and what it is for.</summary>
public sealed record StoredBlob(
    Guid HouseholdId,
    BlobId Blob,
    long Bytes,
    BlobKind Kind,
    DateTimeOffset StoredAt
);
