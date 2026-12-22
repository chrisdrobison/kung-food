using KungFood.DataSources.Imaging;
using KungFood.Repositories;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace KungFood.Imaging.Tests;

/// <summary>The image processor as the host registers it, with any limits overridden through the <c>ImageProcessing</c> section.</summary>
internal static class ImagingHost
{
    public static IImageProcessor CreateProcessor(params (string Key, string Value)[] settings)
    {
        var builder = Host.CreateApplicationBuilder();
        builder.Configuration.AddInMemoryCollection(
            settings.ToDictionary(
                s => $"{ImageProcessingOptions.Section}:{s.Key}",
                s => (string?)s.Value
            )
        );
        builder.AddKungFoodImaging();

        return builder.Build().Services.GetRequiredService<IImageProcessor>();
    }
}
