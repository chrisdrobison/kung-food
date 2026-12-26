using KungFood.Repositories;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;

namespace KungFood.DataSources.PageFetcher;

/// <summary>Registers the guarded page fetcher, with its limits bound from the <c>PageFetcher</c> section.</summary>
public static class PageFetcherServices
{
    public static void AddKungFoodPageFetcher(this IHostApplicationBuilder builder)
    {
        builder.Services.AddSingleton(
            builder.Configuration.GetSection(PageFetcherOptions.Section).Get<PageFetcherOptions>()
                ?? new PageFetcherOptions()
        );
        builder.Services.TryAddSingleton(
            builder.Environment.IsDevelopment()
                ? LoopbackAccess.FromEnvironment()
                : new LoopbackAccess()
        );
        builder.Services.AddSingleton<IPageFetcher, GuardedPageFetcher>();
        builder.Services.AddSingleton<IPublicWeb, PublicWeb>();
        builder.Services.AddSingleton(
            builder
                .Configuration.GetSection(ClientMetadataOptions.Section)
                .Get<ClientMetadataOptions>()
                ?? new ClientMetadataOptions()
        );
        builder.Services.TryAddSingleton(TimeProvider.System);
        builder.Services.AddSingleton<IClientMetadataSource, GuardedClientMetadataSource>();
    }
}
