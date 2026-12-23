namespace KungFood.SampleData.Api;

/// <summary>Keeps the session cookie over plain http, which <c>CookieContainer</c> refuses for a Secure cookie.</summary>
public sealed class CookieSessionHandler()
    : DelegatingHandler(new SocketsHttpHandler { UseCookies = false, AllowAutoRedirect = false })
{
    private readonly Dictionary<string, string> _cookies = [];

    protected override async Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request,
        CancellationToken cancellationToken
    )
    {
        if (_cookies.Count > 0)
            request.Headers.Add(
                "Cookie",
                string.Join("; ", _cookies.Select(c => $"{c.Key}={c.Value}"))
            );

        var response = await base.SendAsync(request, cancellationToken);
        if (response.Headers.TryGetValues("Set-Cookie", out var cookies))
            foreach (var cookie in cookies)
            {
                var pair = cookie.Split(';')[0].Split('=', 2);
                if (pair is [var name, var value and not ""])
                    _cookies[name] = value;
                else
                    _cookies.Remove(pair[0]);
            }
        return response;
    }
}
