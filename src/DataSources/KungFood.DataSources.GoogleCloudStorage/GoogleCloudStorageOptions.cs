using Microsoft.Extensions.Configuration;

namespace KungFood.DataSources.GoogleCloudStorage;

/// <summary>Where the Cloud Storage client connects, bound from the <c>GoogleCloudStorage</c> section.</summary>
public sealed class GoogleCloudStorageOptions
{
    public const string Section = "GoogleCloudStorage";

    /// <summary>The address of a Cloud Storage emulator. Blank talks to Google with Application Default Credentials.</summary>
    public string ServiceUrl { get; init; } = "";

    public static GoogleCloudStorageOptions From(IConfiguration configuration) =>
        configuration.GetSection(Section).Get<GoogleCloudStorageOptions>()
        ?? new GoogleCloudStorageOptions();
}
