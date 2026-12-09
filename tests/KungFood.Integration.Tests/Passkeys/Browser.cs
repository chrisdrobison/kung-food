using System.Net;
using System.Net.Http.Json;
using System.Text;

namespace KungFood.Integration.Tests.Passkeys;

// A browser tab as far as the API can tell: it keeps cookies and sends the request header our own page sends.
// The session cookie is Secure, which a plain-http client would drop, so this jar keeps whatever it is given.
internal sealed class Browser : IDisposable
{
    private readonly CookieJar _jar;
    private readonly HttpClient _http;

    public Browser(Uri baseAddress, bool followRedirects = true, bool navigating = false)
    {
        _jar = new CookieJar(
            new SocketsHttpHandler { UseCookies = false, AllowAutoRedirect = followRedirects }
        );
        _http = new HttpClient(_jar)
        {
            BaseAddress = baseAddress,
            Timeout = TimeSpan.FromSeconds(60),
        };
        if (navigating)
            _http.DefaultRequestHeaders.Accept.ParseAdd("text/html");
        Origin = baseAddress.GetLeftPart(UriPartial.Authority);
    }

    public string Origin { get; }

    public IReadOnlyDictionary<string, string> Cookies => _jar.Cookies;

    public List<string> LastSetCookies => _jar.LastSetCookies;

    public void SetCookies(IReadOnlyDictionary<string, string> cookies) => _jar.Replace(cookies);

    public Task<HttpResponseMessage> Get(string path) => _http.GetAsync(path);

    public Task<HttpResponseMessage> Post(
        string path,
        object? body = null,
        bool withRequestHeader = true
    ) => Send(HttpMethod.Post, path, body, withRequestHeader);

    public Task<HttpResponseMessage> Put(string path, object? body = null) =>
        Send(HttpMethod.Put, path, body, true);

    public Task<HttpResponseMessage> Delete(string path) =>
        Send(HttpMethod.Delete, path, null, true);

    private Task<HttpResponseMessage> Send(
        HttpMethod method,
        string path,
        object? body,
        bool withRequestHeader
    )
    {
        var request = new HttpRequestMessage(method, path);
        if (withRequestHeader)
            request.Headers.Add("X-KF-Request", "1");
        if (body is HttpContent content)
            request.Content = content;
        else if (body is string json)
            request.Content = new StringContent(json, Encoding.UTF8, "application/json");
        else if (body is not null)
            request.Content = JsonContent.Create(body);
        return _http.SendAsync(request);
    }

    public void Dispose() => _http.Dispose();
}
