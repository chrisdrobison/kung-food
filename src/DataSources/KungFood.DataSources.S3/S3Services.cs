using Amazon.Extensions.NETCore.Setup;
using Amazon.S3;
using KungFood.Repositories;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace KungFood.DataSources.S3;

/// <summary>
/// Registers the S3 client, configured from the <c>AWS</c> section, the blob store over the
/// <c>BlobStore</c> bucket, and a health check for the bucket.
/// </summary>
public static class S3Services
{
    public static void AddKungFoodS3(this IHostApplicationBuilder builder)
    {
        builder.Services.AddDefaultAWSOptions(builder.Configuration.GetAWSOptions());

        // Path-style addressing works against real S3 and every emulator; the AWS section cannot set it.
        builder.Services.AddAWSService<IAmazonS3>(
            (client, _) => ((AmazonS3Config)client).ForcePathStyle = true
        );

        builder.Services.AddSingleton(
            builder.Configuration.GetSection(BlobStoreOptions.Section).Get<BlobStoreOptions>()
                ?? new BlobStoreOptions()
        );
        builder.Services.AddSingleton<S3BlobStore>();
        builder.Services.AddSingleton<IBlobStore>(services =>
            services.GetRequiredService<S3BlobStore>()
        );
        builder.Services.AddSingleton<IBlobInventory, S3BlobInventory>();

        builder.Services.AddHealthChecks().AddCheck<BlobStoreHealthCheck>("blob-store");
    }
}
