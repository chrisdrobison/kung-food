namespace KungFood.Application.Storage;

/// <summary>The household's storage used, exactly, and the quota it has.</summary>
/// <param name="QuotaBytes">The household's storage quota in bytes; null is no limit.</param>
public sealed record StorageUsedSummary(long Bytes, long? QuotaBytes);
