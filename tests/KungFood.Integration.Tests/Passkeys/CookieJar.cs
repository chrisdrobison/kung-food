namespace KungFood.Integration.Tests.Passkeys;

internal sealed class CookieJar(HttpMessageHandler inner) : DelegatingHandler(inner)
{
    public Dictionary<string, string> Cookies { get; } = [];

    public List<string> LastSetCookies { get; private set; } = [];

    public void Replace(IReadOnlyDictionary<string, string> cookies)
    {
        Cookies.Clear();
        foreach (var cookie in cookies)
            Cookies[cookie.Key] = cookie.Value;
    }

    protected override async Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request,
        CancellationToken cancellationToken
    )
    {
        if (Cookies.Count > 0)
            request.Headers.Add(
                "Cookie",
                string.Join("; ", Cookies.Select(c => $"{c.Key}={c.Value}"))
            );

        var response = await base.SendAsync(request, cancellationToken);

        LastSetCookies = response.Headers.TryGetValues("Set-Cookie", out var values)
            ? [.. values]
            : [];
        foreach (var setCookie in LastSetCookies)
            Store(setCookie);
        return response;
    }

    private void Store(string setCookie)
    {
        var parts = setCookie.Split(';', StringSplitOptions.TrimEntries);
        var pair = parts[0].Split('=', 2);
        var expired = parts.Any(p =>
            p.StartsWith("expires=", StringComparison.OrdinalIgnoreCase)
            && DateTimeOffset.TryParse(p["expires=".Length..], out var at)
            && at < DateTimeOffset.UtcNow
        );

        if (pair[1].Length == 0 || expired)
            Cookies.Remove(pair[0]);
        else
            Cookies[pair[0]] = pair[1];
    }
}
