using KungFood.Repositories;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace KungFood.DataSources.Imaging;

/// <summary>Registers the image processor, with its limits bound from the <c>ImageProcessing</c> section.</summary>
public static class ImagingServices
{
    public static void AddKungFoodImaging(this IHostApplicationBuilder builder)
    {
        builder.Services.AddSingleton(
            builder
                .Configuration.GetSection(ImageProcessingOptions.Section)
                .Get<ImageProcessingOptions>()
                ?? new ImageProcessingOptions()
        );
        builder.Services.AddSingleton<IImageProcessor, MeziantouImageProcessor>();
    }
}
