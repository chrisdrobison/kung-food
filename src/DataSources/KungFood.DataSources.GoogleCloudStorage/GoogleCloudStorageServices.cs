using Google.Cloud.Storage.V1;
using KungFood.Repositories;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace KungFood.DataSources.GoogleCloudStorage;

/// <summary>
/// Registers the Cloud Storage client, the blob store over the <c>BlobStore</c> bucket (see <c>AddKungFoodBlobs</c>),
/// and a health check for the bucket. The client uses Application Default Credentials unless
/// <c>GoogleCloudStorage:ServiceUrl</c> names an emulator.
/// </summary>
public static class GoogleCloudStorageServices
{
    public static void AddKungFoodGoogleCloudStorage(this IHostApplicationBuilder builder)
    {
        var options = GoogleCloudStorageOptions.From(builder.Configuration);

        builder.Services.AddSingleton(_ =>
            string.IsNullOrWhiteSpace(options.ServiceUrl)
                ? StorageClient.Create()
                : new StorageClientBuilder
                {
                    BaseUri = $"{options.ServiceUrl.TrimEnd('/')}/storage/v1/",
                    UnauthenticatedAccess = true,
                }.Build()
        );
        builder.Services.AddSingleton<GoogleCloudStorageBlobStore>();
        builder.Services.AddSingleton<IBlobStore>(services =>
            services.GetRequiredService<GoogleCloudStorageBlobStore>()
        );
        builder.Services.AddSingleton<IBlobInventory, GoogleCloudStorageBlobInventory>();

        builder.Services.AddHealthChecks().AddCheck<BlobStoreHealthCheck>("blob-store");
    }
}
