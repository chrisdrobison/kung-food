using System.Collections.Concurrent;
using System.Net;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Server.Kestrel.Core;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace KungFood.StandIns;

// A server on a loopback port that speaks the chat completions wire shape, so an OpenAI-compatible client is proven with no internet.
// The answer text is chosen per request, so a test can script a model by the schema it was asked for and the text it was given.
public sealed class StandInChatCompletions : IAsyncDisposable
{
    private readonly WebApplication _app;

    private StandInChatCompletions(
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

    public static Task<StandInChatCompletions> StartAsync(
        string answerText,
        int status = 200,
        int promptTokens = 120,
        int completionTokens = 30
    ) => StartAsync(_ => answerText, status, promptTokens, completionTokens);

    public static async Task<StandInChatCompletions> StartAsync(
        Func<RecordedChatRequest, string> answer,
        int status = 200,
        int promptTokens = 120,
        int completionTokens = 30
    )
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
            var recorded = new RecordedChatRequest(
                context.Request.Method,
                context.Request.Path,
                context.Request.Headers.Authorization.ToString(),
                await reader.ReadToEndAsync()
            );
            requests.Enqueue(recorded);
            context.Response.StatusCode = status;
            context.Response.ContentType = "application/json";
            await context.Response.WriteAsync(
                status == 200
                    ? Completion(answer(recorded), promptTokens, completionTokens)
                    : """{"error":{"message":"stand-in failure"}}"""
            );
        });
        await app.StartAsync();
        return new StandInChatCompletions(
            app,
            new Uri(app.Urls.First().Replace("localhost", "127.0.0.1")),
            requests
        );
    }

    private static string Completion(string text, int promptTokens, int completionTokens) =>
        System.Text.Json.JsonSerializer.Serialize(
            new
            {
                id = "chatcmpl-stand-in",
                @object = "chat.completion",
                created = 1,
                model = "stand-in",
                choices = new[]
                {
                    new
                    {
                        index = 0,
                        message = new { role = "assistant", content = text },
                        finish_reason = "stop",
                    },
                },
                usage = new
                {
                    prompt_tokens = promptTokens,
                    completion_tokens = completionTokens,
                    total_tokens = promptTokens + completionTokens,
                },
            }
        );

    public async ValueTask DisposeAsync()
    {
        await _app.StopAsync();
        await _app.DisposeAsync();
    }
}
