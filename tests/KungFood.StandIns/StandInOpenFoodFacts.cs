using System.Collections.Concurrent;
using System.Net;
using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace KungFood.StandIns;

/// <summary>Open Food Facts' product endpoint, answering per barcode (404 if unknown) and recording requests.</summary>
public sealed class StandInOpenFoodFacts : IAsyncDisposable
{
    private readonly ConcurrentDictionary<string, Answer> _answers = new();
    private readonly ConcurrentQueue<RecordedOpenFoodFactsRequest> _requests = new();
    private WebApplication? _app;

    public string BaseUrl { get; private set; } = "";

    public IReadOnlyList<RecordedOpenFoodFactsRequest> Requests => [.. _requests];

    public static async Task<StandInOpenFoodFacts> StartAsync()
    {
        var standIn = new StandInOpenFoodFacts();
        await standIn.StartListeningAsync();
        return standIn;
    }

    public IReadOnlyList<RecordedOpenFoodFactsRequest> GetRequestsFor(string barcode) =>
        [.. _requests.Where(request => request.Barcode == barcode)];

    /// <summary>Adds a product; categories run from most general.</summary>
    public void AddProduct(
        string barcode,
        string? productName = null,
        string? genericName = null,
        params string[] categories
    ) =>
        _answers[barcode] = new Answer(
            HttpStatusCode.OK,
            JsonSerializer.Serialize(
                new
                {
                    code = barcode,
                    status = 1,
                    product = new
                    {
                        product_name = productName,
                        generic_name = genericName,
                        categories_hierarchy = categories,
                    },
                }
            )
        );

    public void AnswerNotFound(string barcode) =>
        _answers[barcode] = new Answer(
            HttpStatusCode.NotFound,
            """{"code":"","status":0,"status_verbose":"product not found"}"""
        );

    public void AnswerStatusZero(string barcode) =>
        _answers[barcode] = new Answer(
            HttpStatusCode.OK,
            """{"code":"","status":0,"status_verbose":"product not found"}"""
        );

    public void FailBarcode(
        string barcode,
        HttpStatusCode status = HttpStatusCode.InternalServerError
    ) => _answers[barcode] = new Answer(status, "oops");

    public void AnswerUnreadably(string barcode) =>
        _answers[barcode] = new Answer(HttpStatusCode.OK, "<html>not json</html>");

    public void DelayAnswer(string barcode, TimeSpan delay) =>
        _answers[barcode] = new Answer(
            HttpStatusCode.OK,
            """{"status":1,"product":{"product_name":"Late"}}"""
        )
        {
            Delay = delay,
        };

    private async Task StartListeningAsync()
    {
        var builder = WebApplication.CreateSlimBuilder();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Logging.ClearProviders();
        var app = builder.Build();
        app.MapGet("/api/v2/product/{code}", (HttpContext context, string code) =>
            Read(context, code)
        );
        await app.StartAsync();
        BaseUrl = app
            .Services.GetRequiredService<IServer>()
            .Features.Get<IServerAddressesFeature>()!
            .Addresses.Single()
            .TrimEnd('/');
        _app = app;
    }

    private async Task Read(HttpContext context, string code)
    {
        var request = context.Request;
        _requests.Enqueue(
            new RecordedOpenFoodFactsRequest(
                code,
                request.Path + request.QueryString,
                request.Headers.UserAgent.ToString()
            )
        );
        var response = context.Response;
        if (!_answers.TryGetValue(code, out var answer))
        {
            response.StatusCode = StatusCodes.Status404NotFound;
            response.ContentType = "application/json";
            await response.WriteAsync(
                """{"code":"","status":0,"status_verbose":"product not found"}"""
            );
            return;
        }

        if (answer.Delay is { } delay)
            await Task.Delay(delay, context.RequestAborted);
        response.StatusCode = (int)answer.Status;
        response.ContentType = "application/json";
        await response.WriteAsync(answer.Body);
    }

    public async ValueTask DisposeAsync()
    {
        if (_app is not null)
            await _app.DisposeAsync();
    }

    private sealed record Answer(HttpStatusCode Status, string Body)
    {
        public TimeSpan? Delay { get; init; }
    }
}
