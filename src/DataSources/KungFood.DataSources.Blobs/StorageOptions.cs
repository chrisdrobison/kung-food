using KungFood.Domain.Storage;
using Microsoft.Extensions.Configuration;

namespace KungFood.DataSources.Blobs;

/// <summary>The <c>Storage</c> section: the starting storage quota per household.</summary>
public sealed class StorageOptions
{
    public const string Section = "Storage";

    /// <summary>What one household may store, in whole megabytes (1 MB is 1,048,576 bytes), from 1 to 1048576; 0 is no limit. The starting value: a default saved on the admin Settings page wins, and a household's own quota wins over both.</summary>
    public int HouseholdQuotaMb { get; init; } = 1024;

    public static StorageOptions From(IConfiguration configuration) =>
        configuration.GetSection(Section).Get<StorageOptions>() ?? new StorageOptions();

    /// <summary>The configured quota; a value out of range stops the start.</summary>
    public StorageQuota GetQuota() => StorageQuota.FromSaved(HouseholdQuotaMb);
}
