using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace KungFood.DataSources.Blobs;

/// <summary>Registers the <c>BlobStore</c> settings both blob store libraries read.</summary>
public static class BlobsServices
{
    public static void AddKungFoodBlobs(this IHostApplicationBuilder builder) =>
        builder.Services.AddSingleton(BlobStoreOptions.From(builder.Configuration));
}
