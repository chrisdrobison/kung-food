namespace KungFood.Domain.Storage;

/// <summary>What a household may store: a limit in bytes, or no limit.</summary>
public sealed record StorageQuota
{
    public const int MinMegabytes = 1;
    public const int MaxMegabytes = 1_048_576;
    public const long BytesPerMegabyte = 1_048_576;

    public static readonly StorageQuota NoLimit = new((long?)null);

    private StorageQuota(long? limitBytes) => LimitBytes = limitBytes;

    /// <summary>The limit in bytes; null means no limit.</summary>
    public long? LimitBytes { get; }

    /// <summary>True for a whole number of megabytes from 1 to 1,048,576 (a terabyte).</summary>
    public static bool IsValidMegabytes(int megabytes) =>
        megabytes is >= MinMegabytes and <= MaxMegabytes;

    public static StorageQuota OfMegabytes(int megabytes)
    {
        if (!IsValidMegabytes(megabytes))
            throw new ArgumentOutOfRangeException(nameof(megabytes));
        return new StorageQuota(megabytes * BytesPerMegabyte);
    }

    /// <summary>A quota as it is saved or configured: 0 is no limit.</summary>
    public static StorageQuota FromSaved(int megabytes) =>
        megabytes == 0 ? NoLimit : OfMegabytes(megabytes);

    /// <summary>True when what is used has reached the quota: a single upload is then refused.</summary>
    public bool IsReached(long usedBytes) => LimitBytes is { } limit && usedBytes >= limit;

    /// <summary>True when an archive of this size is no larger than what is left of the quota.</summary>
    public bool Fits(long usedBytes, long archiveBytes) =>
        LimitBytes is not { } limit || archiveBytes <= limit - usedBytes;
}
