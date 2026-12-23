using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;

namespace KungFood.SampleData.Api;

/// <summary>One signed-in person's calls to the API; a refusal stops the run.</summary>
public sealed class ApiClient : IDisposable
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    private readonly HttpClient _http;

    public ApiClient(Uri address)
    {
        _http = new HttpClient(new CookieSessionHandler()) { BaseAddress = address };
        _http.DefaultRequestHeaders.Add("X-KF-Request", "1");
    }

    public async Task<bool> TryPostAsync<TBody>(string path, TBody body)
    {
        using var response = await _http.PostAsJsonAsync(path, body, Json);
        return response.IsSuccessStatusCode;
    }

    public Task<T> GetAsync<T>(string path, string item) =>
        ReadAsync<T>(HttpMethod.Get, path, null, item);

    public Task<T> PostAsync<T>(string path, object? body, string item) =>
        ReadAsync<T>(HttpMethod.Post, path, CreateJsonContent(body), item);

    public Task<T> PutAsync<T>(string path, object? body, string item) =>
        ReadAsync<T>(HttpMethod.Put, path, CreateJsonContent(body), item);

    public async Task PostAsync(string path, object? body, string item) =>
        (await SendAsync(HttpMethod.Post, path, CreateJsonContent(body), item)).Dispose();

    public async Task PutAsync(string path, object? body, string item) =>
        (await SendAsync(HttpMethod.Put, path, CreateJsonContent(body), item)).Dispose();

    public async Task PutFileAsync(string path, string file, string contentType, string item)
    {
        var content = new ByteArrayContent(await File.ReadAllBytesAsync(file));
        content.Headers.ContentType = new MediaTypeHeaderValue(contentType);
        var form = new MultipartFormDataContent { { content, "file", Path.GetFileName(file) } };
        (await SendAsync(HttpMethod.Put, path, form, item)).Dispose();
    }

    private static HttpContent? CreateJsonContent(object? body) =>
        body is null ? null : JsonContent.Create(body, body.GetType(), options: Json);

    private async Task<T> ReadAsync<T>(
        HttpMethod method,
        string path,
        HttpContent? content,
        string item
    )
    {
        using var response = await SendAsync(method, path, content, item);
        return (await response.Content.ReadFromJsonAsync<T>(Json))!;
    }

    private async Task<HttpResponseMessage> SendAsync(
        HttpMethod method,
        string path,
        HttpContent? content,
        string item
    )
    {
        using var request = new HttpRequestMessage(method, path) { Content = content };
        var response = await _http.SendAsync(request);
        if (response.IsSuccessStatusCode)
            return response;

        var reason = await ReadRefusalAsync(response);
        response.Dispose();
        throw new SampleDataException($"{item}: {reason}");
    }

    private static async Task<string> ReadRefusalAsync(HttpResponseMessage response)
    {
        var text = await response.Content.ReadAsStringAsync();
        var status = $"{(int)response.StatusCode} {response.StatusCode}";
        if (response.StatusCode == HttpStatusCode.NotFound && text.Length == 0)
            return status;
        try
        {
            using var problem = JsonDocument.Parse(text);
            var said = new[] { "title", "detail" }
                .Select(name =>
                    problem.RootElement.TryGetProperty(name, out var value)
                        ? value.ToString()
                        : null
                )
                .Where(value => !string.IsNullOrEmpty(value));
            return $"{status}. {string.Join(" ", said)}";
        }
        catch (JsonException)
        {
            return $"{status}. {text}";
        }
    }

    public void Dispose() => _http.Dispose();
}
