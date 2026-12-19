namespace KungFood.Domain.Blobs;

/// <summary>An object a bucket listing found under a household, with its exact size.</summary>
public sealed record ListedBlob(
    Guid HouseholdId,
    BlobId Blob,
    long Bytes,
    DateTimeOffset LastModified
);
