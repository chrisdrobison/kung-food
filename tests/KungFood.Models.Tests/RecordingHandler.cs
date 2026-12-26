using System.Collections.Concurrent;
using System.Net;
using System.Text;

namespace KungFood.Models.Tests;

/// <summary>Stands where a provider's HttpClient would reach the network: records each request and answers it, so nothing leaves the machine.</summary>
internal sealed class RecordingHandler(string answer, HttpStatusCode status = HttpStatusCode.OK)
    : HttpMessageHandler
{
    public ConcurrentQueue<RecordedProviderRequest> Requests { get; } = new();

    protected override async Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request,
        CancellationToken cancellationToken
    )
    {
        var body = request.Content is { } content
            ? await content.ReadAsStringAsync(cancellationToken)
            : "";
        Requests.Enqueue(
            new RecordedProviderRequest(request.RequestUri!, request.Headers.ToString(), body)
        );
        return new HttpResponseMessage(status)
        {
            Content = new StringContent(answer, Encoding.UTF8, "application/json"),
            RequestMessage = request,
        };
    }
}
