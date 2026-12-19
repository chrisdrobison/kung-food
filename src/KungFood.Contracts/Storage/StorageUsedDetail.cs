namespace KungFood.Contracts;

/// <summary>What the household has stored: photos, imported files and uploaded archives.</summary>
/// <param name="Bytes">The exact total, in bytes. Rounding is for display.</param>
public sealed record StorageUsedDetail(long Bytes);
