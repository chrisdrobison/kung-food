using Microsoft.Extensions.Configuration;

namespace KungFood.DataSources.Blobs;

/// <summary>Which store keeps household blobs and the bucket they go in, bound from the <c>BlobStore</c> section.</summary>
public sealed class BlobStoreOptions
{
    public const string Section = "BlobStore";

    /// <summary>Which store keeps household blobs: <c>S3</c> for any S3-compatible store, <c>GoogleCloudStorage</c> for a Google Cloud Storage or Firebase Storage bucket.</summary>
    public BlobStoreProvider Provider { get; init; } = BlobStoreProvider.S3;

    /// <summary>The name of the bucket.</summary>
    public string Bucket { get; init; } = "blobs";

    public static BlobStoreOptions From(IConfiguration configuration) =>
        configuration.GetSection(Section).Get<BlobStoreOptions>() ?? new BlobStoreOptions();
}
