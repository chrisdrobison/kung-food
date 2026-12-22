using KungFood.Repositories;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace KungFood.DataSources.YtDlp;

/// <summary>Registers the YouTube video reader. It has no settings: yt-dlp on the PATH is on, none is off.</summary>
public static class YtDlpServices
{
    public static void AddKungFoodYtDlp(this IHostApplicationBuilder builder) =>
        builder.Services.AddSingleton<IVideoReader>(services => new YtDlpVideoReader(
            services.GetRequiredService<ILogger<YtDlpVideoReader>>()
        ));
}
