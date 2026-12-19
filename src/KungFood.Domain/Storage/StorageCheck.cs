namespace KungFood.Domain.Storage;

/// <summary>What one run of a storage check found, as it is kept.</summary>
public sealed record StorageCheck(
    StorageCheckKind Kind,
    DateTimeOffset RanAt,
    int ObjectsListed,
    int RowsAdded,
    int UnrecordedCount,
    long UnrecordedBytes,
    int MissingCount,
    long MissingBytes
);
