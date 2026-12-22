using Aspire.Hosting.Testing;
using KungFood.DataSources.Blobs;
using KungFood.DataSources.GoogleCloudStorage;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;

namespace KungFood.Integration.Tests.Blobs;

/// <summary>A host that registers the Cloud Storage data source against the emulator the AppHost started.</summary>
internal static class GoogleCloudBlobStoreHosts
{
    public static IHost CreateHost(RunningSystem system, string bucket)
    {
        var builder = Microsoft.Extensions.Hosting.Host.CreateApplicationBuilder();
        builder.Configuration.AddInMemoryCollection(
            new Dictionary<string, string?>
            {
                ["BlobStore:Provider"] = nameof(BlobStoreProvider.GoogleCloudStorage),
                ["BlobStore:Bucket"] = bucket,
                ["GoogleCloudStorage:ServiceUrl"] = system.App.GetEndpoint("gcs", "api").ToString(),
            }
        );
        builder.AddKungFoodBlobs();
        builder.AddKungFoodGoogleCloudStorage();

        return builder.Build();
    }
}
