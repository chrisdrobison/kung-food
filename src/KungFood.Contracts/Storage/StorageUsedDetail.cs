namespace KungFood.Contracts;

/// <summary>What the household has stored: photos, imported files and uploaded archives.</summary>
/// <param name="Bytes">The exact total, in bytes. Rounding is for display.</param>
/// <param name="QuotaBytes">The household's storage quota in bytes: its own, else the server's default; null is no limit.</param>
public sealed record StorageUsedDetail(long Bytes, long? QuotaBytes);
