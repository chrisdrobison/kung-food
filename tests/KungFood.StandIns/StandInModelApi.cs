using System.Collections.Concurrent;
using System.Net;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Server.Kestrel.Core;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace KungFood.StandIns;

// A loopback server that records every request and answers each with a body the test chose, so a provider's own wire shape (Anthropic messages, Bedrock Converse) can be seen without the internet.
public sealed class StandInModelApi : IAsyncDisposable
{
    private readonly WebApplication _app;

    private StandInModelApi(
        WebApplication app,
        Uri address,
        ConcurrentQueue<RecordedChatRequest> requests
    )
    {
        _app = app;
        Address = address;
        Requests = requests;
    }

    public Uri Address { get; }

    public ConcurrentQueue<RecordedChatRequest> Requests { get; }

    public static async Task<StandInModelApi> StartAsync(string responseBody, int status = 200)
    {
        var requests = new ConcurrentQueue<RecordedChatRequest>();
        var builder = WebApplication.CreateSlimBuilder();
        builder.Logging.ClearProviders();
        builder.WebHost.ConfigureKestrel(kestrel =>
            kestrel.Listen(IPAddress.Loopback, 0, listen => listen.Protocols = HttpProtocols.Http1)
        );
        var app = builder.Build();
        app.Run(async context =>
        {
            using var reader = new StreamReader(context.Request.Body);
            requests.Enqueue(
                new RecordedChatRequest(
                    context.Request.Method,
                    context.Request.Path,
                    context.Request.Headers.Authorization.ToString(),
                    await reader.ReadToEndAsync()
                )
            );
            context.Response.StatusCode = status;
            context.Response.ContentType = "application/json";
            await context.Response.WriteAsync(responseBody);
        });
        await app.StartAsync();
        return new StandInModelApi(
            app,
            new Uri(app.Urls.First().Replace("localhost", "127.0.0.1")),
            requests
        );
    }

    public async ValueTask DisposeAsync()
    {
        await _app.StopAsync();
        await _app.DisposeAsync();
    }
}
