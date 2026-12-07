namespace KungFood.DataSources.S3;

/// <summary>The bucket household blobs go in, bound from the <c>BlobStore</c> section.</summary>
public sealed class BlobStoreOptions
{
    public const string Section = "BlobStore";

    public string Bucket { get; init; } = "blobs";
}
