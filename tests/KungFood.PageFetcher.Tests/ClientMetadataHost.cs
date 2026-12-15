using KungFood.DataSources.PageFetcher;
using KungFood.Repositories;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace KungFood.PageFetcher.Tests;

// Builds the client metadata source the way a host does. The document host is a local server: every allowed host is answered by it,
// as the options say only a test may arrange.
internal static class ClientMetadataHost
{
    public const string ClientId = "https://claude.ai/oauth/client.json";

    public static ServiceProvider Build(
        LocalSite? site = null,
        string[]? extraHosts = null,
        TimeSpan? timeout = null,
        TimeProvider? clock = null
    )
    {
        var builder = Host.CreateApplicationBuilder();
        var pages = $"{PageFetcherOptions.Section}:";
        var section = $"{ClientMetadataOptions.Section}:";
        if (site is not null)
        {
            builder.Configuration[pages + nameof(PageFetcherOptions.AllowLoopbackForTests)] =
                "true";
            builder.Configuration[section + nameof(ClientMetadataOptions.LoopbackOriginForTests)] =
                site.Address.ToString();
        }

        foreach (var (host, index) in (extraHosts ?? []).Select((h, i) => (h, i)))
            builder.Configuration[$"{section}{nameof(ClientMetadataOptions.ExtraHosts)}:{index}"] =
                host;
        if (timeout is { } time)
            builder.Configuration[section + nameof(ClientMetadataOptions.Timeout)] =
                time.ToString();
        if (clock is not null)
            builder.Services.AddSingleton(clock);
        builder.AddKungFoodPageFetcher();
        return builder.Services.BuildServiceProvider();
    }

    public static IClientMetadataSource Source(this ServiceProvider services) =>
        services.GetRequiredService<IClientMetadataSource>();

    public static string Document(string clientId = ClientId, string? extra = null) =>
        $$"""{"client_id":"{{clientId}}","client_name":"Claude","redirect_uris":["https://claude.ai/api/mcp/auth_callback"]{{(extra is null ? "" : "," + extra)}}}""";
}
