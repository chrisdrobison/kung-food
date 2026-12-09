using System.Text;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace KungFood.StandIns;

// A web site on a loopback port that serves the pages a test gives it, as UTF-8 HTML. It has no robots.txt.
// The API fetches it only when the system was started with PageFetcher:AllowLoopbackForTests, which only test fixtures set.
public sealed class StandInRecipeSite : IAsyncDisposable
{
    private readonly WebApplication _app;

    private StandInRecipeSite(WebApplication app, Uri address)
    {
        _app = app;
        Address = address;
    }

    public Uri Address { get; }

    public Uri UrlOf(string path) => new(Address, path);

    /// <param name="pages">The HTML to serve, by absolute path such as <c>/lentil-stew</c>.</param>
    public static async Task<StandInRecipeSite> StartAsync(
        IReadOnlyDictionary<string, string> pages
    )
    {
        var builder = WebApplication.CreateSlimBuilder();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Logging.ClearProviders();
        var app = builder.Build();
        app.Run(async context =>
        {
            if (!pages.TryGetValue(context.Request.Path.Value ?? "", out var html))
            {
                context.Response.StatusCode = StatusCodes.Status404NotFound;
                return;
            }

            context.Response.ContentType = "text/html; charset=utf-8";
            await context.Response.Body.WriteAsync(Encoding.UTF8.GetBytes(html));
        });
        await app.StartAsync();
        var address = app
            .Services.GetRequiredService<IServer>()
            .Features.Get<IServerAddressesFeature>()!
            .Addresses.Single();
        return new StandInRecipeSite(app, new Uri(address));
    }

    public async ValueTask DisposeAsync() => await _app.DisposeAsync();
}
