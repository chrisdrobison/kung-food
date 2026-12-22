using Aspire.Hosting.Testing;
using KungFood.DataSources.Blobs;
using KungFood.DataSources.S3;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace KungFood.Integration.Tests.Blobs;

/// <summary>A host that registers the S3 data source against the emulator the AppHost started.</summary>
internal static class S3BlobStoreHosts
{
    public static IHost CreateHost(RunningSystem system, string bucket)
    {
        // The SDK reads credentials from the environment; the emulator takes any non-empty pair.
        Environment.SetEnvironmentVariable("AWS_ACCESS_KEY_ID", "test");
        Environment.SetEnvironmentVariable("AWS_SECRET_ACCESS_KEY", "test");

        var builder = Microsoft.Extensions.Hosting.Host.CreateApplicationBuilder();
        builder.Configuration.AddInMemoryCollection(
            new Dictionary<string, string?>
            {
                ["AWS:ServiceURL"] = system.App.GetEndpoint("s3", "edge").ToString(),
                ["AWS:AuthenticationRegion"] = "us-east-1",
                ["BlobStore:Bucket"] = bucket,
            }
        );
        builder.AddKungFoodBlobs();
        builder.AddKungFoodS3();

        return builder.Build();
    }
}
