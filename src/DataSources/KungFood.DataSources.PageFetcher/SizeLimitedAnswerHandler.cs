namespace KungFood.DataSources.PageFetcher;

/// <summary>Reads each answer whole before handing it on, and fails one over the limit, whatever its Content-Length says.</summary>
internal sealed class SizeLimitedAnswerHandler(long limit, HttpMessageHandler inner)
    : DelegatingHandler(inner)
{
    protected override HttpResponseMessage Send(
        HttpRequestMessage request,
        CancellationToken cancellationToken
    ) => throw new NotSupportedException("Only asynchronous calls are held to the size limit.");

    protected override async Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request,
        CancellationToken cancellationToken
    )
    {
        var response = await base.SendAsync(request, cancellationToken);
        try
        {
            await response.Content.LoadIntoBufferAsync(limit, cancellationToken);
            return response;
        }
        catch
        {
            response.Dispose();
            throw;
        }
    }
}
