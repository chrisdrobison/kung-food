using System.Collections.Concurrent;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace KungFood.StandIns;

// The host a client's metadata document is served from, on a loopback port: it answers by path with the JSON a test gives it, or 404.
// The API asks it in place of claude.ai only when started with ClientMetadata:LoopbackOriginForTests and PageFetcher:AllowLoopbackForTests, which only test fixtures set.
public sealed class StandInClientSite : IAsyncDisposable
{
    private readonly WebApplication _app;
    private readonly ConcurrentDictionary<string, string> _documents = new();
    private int _requests;
    private readonly ConcurrentDictionary<string, ClientSiteMode> _modes = new();

    private StandInClientSite(WebApplication app, Uri address)
    {
        _app = app;
        Address = address;
    }

    public Uri Address { get; }

    /// <summary>How the site answers for one client_id; the others are not affected, so tests can run side by side.</summary>
    public void Behave(string clientId, ClientSiteMode mode) =>
        _modes[new Uri(clientId).AbsolutePath] = mode;

    public int Requests => Volatile.Read(ref _requests);

    public static async Task<StandInClientSite> StartAsync()
    {
        StandInClientSite? site = null;
        var builder = WebApplication.CreateSlimBuilder();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Logging.ClearProviders();
        var app = builder.Build();
        app.Run(async context =>
        {
            Interlocked.Increment(ref site!._requests);
            if (
                site._modes.GetValueOrDefault(context.Request.Path.Value ?? "")
                == ClientSiteMode.Down
            )
            {
                context.Abort();
                return;
            }

            if (
                site._modes.GetValueOrDefault(context.Request.Path.Value ?? "")
                == ClientSiteMode.ServerError
            )
            {
                context.Response.StatusCode = StatusCodes.Status500InternalServerError;
                return;
            }

            if (!site._documents.TryGetValue(context.Request.Path.Value ?? "", out var json))
            {
                context.Response.StatusCode = StatusCodes.Status404NotFound;
                return;
            }

            context.Response.ContentType = "application/json";
            context.Response.Headers.CacheControl = "no-store";
            await context.Response.WriteAsync(json);
        });
        await app.StartAsync();
        var address = app
            .Services.GetRequiredService<IServer>()
            .Features.Get<IServerAddressesFeature>()!
            .Addresses.Single();
        site = new StandInClientSite(app, new Uri(address));
        return site;
    }

    /// <summary>Serves a document for a client and returns its client_id, as the API sees it on claude.ai.</summary>
    public string Serve(string name, string[] redirectUris, string? clientName = null)
    {
        var path = $"/oauth/{name}.json";
        var clientId = $"https://claude.ai{path}";
        var redirects = string.Join(",", redirectUris.Select(u => $"\"{u}\""));
        _documents[path] =
            $$"""{"client_id":"{{clientId}}","client_name":"{{clientName ?? "Stand-in assistant"}}","redirect_uris":[{{redirects}}],"token_endpoint_auth_method":"none"}""";
        return clientId;
    }

    /// <summary>Replaces what is served for a client_id with the JSON given, as a client that changed its document would.</summary>
    public void Replace(string clientId, string json) =>
        _documents[new Uri(clientId).AbsolutePath] = json;

    public ValueTask DisposeAsync() => _app.DisposeAsync();
}
