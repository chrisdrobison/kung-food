using KungFood.Repositories;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace KungFood.DataSources.YtDlp;

/// <summary>Adds the YouTube video reader to an application.</summary>
public static class YtDlpServices
{
    /// <summary>Registers <see cref="IVideoReader"/> with the reader that runs the yt-dlp found on the PATH.</summary>
    public static void AddKungFoodYtDlp(this IHostApplicationBuilder builder) =>
        builder.Services.AddSingleton<IVideoReader>(services => new YtDlpVideoReader(
            services.GetRequiredService<ILogger<YtDlpVideoReader>>()
        ));
}
