using System.Text;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace KungFood.StandIns;

// A web site on a loopback port that serves the pages a test gives it, as UTF-8 HTML, and the images it is given under /images. It has no robots.txt unless a test gives it one.
// An image address on example.com/images in a page is rewritten to this site's own, so no page sends the API to the internet; the image is a 404 unless a test serves it.
// The API fetches it only when the system was started with PageFetcher:AllowLoopbackForTests, which only test fixtures set.
public sealed class StandInRecipeSite : IAsyncDisposable
{
    private readonly WebApplication _app;

    private StandInRecipeSite(WebApplication app, Uri address)
    {
        _app = app;
        Address = address;
    }

    private const string ExampleImages = "https://example.com/images/";

    public Uri Address { get; }

    public Uri UrlOf(string path) => new(Address, path);

    /// <param name="pages">The HTML to serve, by absolute path such as <c>/lentil-stew</c>.</param>
    /// <param name="images">The image bytes to serve as JPEG, by absolute path such as <c>/images/lentil-stew.jpg</c>.</param>
    /// <param name="robots">The text of <c>/robots.txt</c>; without it the path is a 404.</param>
    public static async Task<StandInRecipeSite> StartAsync(
        IReadOnlyDictionary<string, string> pages,
        IReadOnlyDictionary<string, byte[]>? images = null,
        string? robots = null
    )
    {
        var address = "";
        var builder = WebApplication.CreateSlimBuilder();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Logging.ClearProviders();
        var app = builder.Build();
        app.Run(async context =>
        {
            if (
                images is not null
                && images.TryGetValue(context.Request.Path.Value ?? "", out var image)
            )
            {
                context.Response.ContentType = "image/jpeg";
                await context.Response.Body.WriteAsync(image);
                return;
            }

            if (robots is not null && context.Request.Path.Value == "/robots.txt")
            {
                context.Response.ContentType = "text/plain; charset=utf-8";
                await context.Response.Body.WriteAsync(Encoding.UTF8.GetBytes(robots));
                return;
            }

            if (!pages.TryGetValue(context.Request.Path.Value ?? "", out var html))
            {
                context.Response.StatusCode = StatusCodes.Status404NotFound;
                return;
            }

            context.Response.ContentType = "text/html; charset=utf-8";
            await context.Response.Body.WriteAsync(
                Encoding.UTF8.GetBytes(html.Replace(ExampleImages, address + "/images/"))
            );
        });
        await app.StartAsync();
        address = app
            .Services.GetRequiredService<IServer>()
            .Features.Get<IServerAddressesFeature>()!
            .Addresses.Single();
        return new StandInRecipeSite(app, new Uri(address));
    }

    public async ValueTask DisposeAsync() => await _app.DisposeAsync();
}
