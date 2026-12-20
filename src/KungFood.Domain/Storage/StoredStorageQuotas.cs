namespace KungFood.Domain.Storage;

/// <summary>The quotas that were saved for a household: its own, and the server's default, in megabytes where 0 is no limit. Null is never saved.</summary>
public sealed record StoredStorageQuotas(int? Own, int? Default);
