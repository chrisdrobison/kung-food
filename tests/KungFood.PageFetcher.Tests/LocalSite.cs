using System.Collections.Concurrent;
using System.Net;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Server.Kestrel.Core;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace KungFood.PageFetcher.Tests;

// A web server on a loopback port that answers each request with the handler a test gives it.
internal sealed class LocalSite : IAsyncDisposable
{
    private readonly WebApplication _app;

    private LocalSite(WebApplication app, Uri address, ConcurrentQueue<RecordedRequest> requests)
    {
        _app = app;
        Address = address;
        Requests = requests;
    }

    public Uri Address { get; }

    public ConcurrentQueue<RecordedRequest> Requests { get; }

    public Uri Url(string path) => new(Address, path);

    public static async Task<LocalSite> StartAsync(
        Func<HttpContext, Task> handler,
        string? robots = null,
        Func<HttpContext, Task>? robotsHandler = null
    )
    {
        var requests = new ConcurrentQueue<RecordedRequest>();
        var builder = WebApplication.CreateSlimBuilder();
        builder.Logging.ClearProviders();
        builder.WebHost.ConfigureKestrel(kestrel =>
            kestrel.Listen(IPAddress.Loopback, 0, listen => listen.Protocols = HttpProtocols.Http1)
        );
        var app = builder.Build();
        app.Run(context =>
        {
            requests.Enqueue(
                new RecordedRequest(
                    context.Request.Path + context.Request.QueryString,
                    context.Request.Headers.UserAgent.ToString(),
                    context.Request.Headers.Cookie.ToString()
                )
            );
            if (context.Request.Path != "/robots.txt")
                return handler(context);
            if (robotsHandler is not null)
                return robotsHandler(context);

            context.Response.StatusCode = robots is null ? 404 : 200;
            context.Response.ContentType = "text/plain";
            return robots is null ? Task.CompletedTask : context.Response.WriteAsync(robots);
        });
        await app.StartAsync();
        var address = new Uri(app.Urls.First());
        return new LocalSite(app, address, requests);
    }

    public async ValueTask DisposeAsync() => await _app.DisposeAsync();
}
