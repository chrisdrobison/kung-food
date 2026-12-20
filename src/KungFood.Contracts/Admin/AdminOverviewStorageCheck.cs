namespace KungFood.Contracts;

/// <summary>What the latest reconcile of the bucket with the ledger found.</summary>
/// <param name="RanAt">When it ran.</param>
/// <param name="UnrecordedCount">Files in the bucket with no ledger entry.</param>
/// <param name="UnrecordedBytes">The size of those files, exactly, in bytes.</param>
/// <param name="MissingCount">Ledger entries with no file.</param>
/// <param name="MissingBytes">The size those entries record, exactly, in bytes.</param>
public sealed record AdminOverviewStorageCheck(
    DateTimeOffset RanAt,
    int UnrecordedCount,
    long UnrecordedBytes,
    int MissingCount,
    long MissingBytes
);
