namespace KungFood.DataSources.Models.Anthropic;

/// <summary>
/// Sends a household's call with the headers it needs and no other, because the SDK adds <c>ANTHROPIC_CUSTOM_HEADERS</c>
/// to every request and offers no way to turn that off.
/// </summary>
internal sealed class KeepOwnHeadersHandler : DelegatingHandler
{
    private static readonly HashSet<string> Needed = new(StringComparer.OrdinalIgnoreCase)
    {
        "Authorization",
        "anthropic-version",
    };

    protected override Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request,
        CancellationToken cancellationToken
    )
    {
        foreach (var name in request.Headers.Select(header => header.Key).ToList())
            if (!Needed.Contains(name))
                request.Headers.Remove(name);
        return base.SendAsync(request, cancellationToken);
    }
}
