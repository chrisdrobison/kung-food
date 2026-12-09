using KungFood.DataSources.PageFetcher;
using KungFood.Repositories;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace KungFood.PageFetcher.Tests;

// Builds the fetcher the way a host does. A test that serves a page from LocalSite must allow loopback, as the options say only a test may.
internal static class FetcherHost
{
    public static ServiceProvider Build(
        bool allowLoopback = true,
        long? maxBytes = null,
        TimeSpan? timeout = null,
        long? imageMaxBytes = null,
        TimeSpan? imageTimeout = null
    )
    {
        var builder = Host.CreateApplicationBuilder();
        var section = $"{PageFetcherOptions.Section}:";
        if (allowLoopback)
            builder.Configuration[section + nameof(PageFetcherOptions.AllowLoopbackForTests)] =
                "true";
        if (maxBytes is { } bytes)
            builder.Configuration[section + nameof(PageFetcherOptions.MaxBytes)] = bytes.ToString();
        if (timeout is { } time)
            builder.Configuration[section + nameof(PageFetcherOptions.Timeout)] = time.ToString();
        if (imageMaxBytes is { } imageBytes)
            builder.Configuration[section + nameof(PageFetcherOptions.ImageMaxBytes)] =
                imageBytes.ToString();
        if (imageTimeout is { } imageTime)
            builder.Configuration[section + nameof(PageFetcherOptions.ImageTimeout)] =
                imageTime.ToString();
        builder.AddKungFoodPageFetcher();
        return builder.Services.BuildServiceProvider();
    }

    public static IPageFetcher Fetcher(this ServiceProvider services) =>
        services.GetRequiredService<IPageFetcher>();
}
