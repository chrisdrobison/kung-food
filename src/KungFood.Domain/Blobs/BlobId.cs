namespace KungFood.Domain.Blobs;

/// <summary>The id a blob store issues for a blob it keeps. It names a blob only within one household.</summary>
public readonly record struct BlobId(Guid Value);
