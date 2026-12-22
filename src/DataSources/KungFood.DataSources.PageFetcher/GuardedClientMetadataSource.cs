using System.Collections.Concurrent;
using System.Net;
using System.Net.Sockets;
using KungFood.Domain.OAuth;
using KungFood.Repositories;

namespace KungFood.DataSources.PageFetcher;

/// <summary>
/// Gets a client's metadata document from an allowed host and nothing else: https only, no redirect followed, public addresses only,
/// a size cap counted while reading, a time limit, status 200 and JSON only. A good document is cached by its headers; an error never is.
/// </summary>
internal sealed class GuardedClientMetadataSource : IClientMetadataSource, IDisposable
{
    private const int CacheLimit = 1000;

    private sealed record CachedDocument(ClientMetadataDocument Document, DateTimeOffset Until);

    private readonly ClientMetadataOptions _options;
    private readonly bool _allowLoopback;
    private readonly string? _loopbackOrigin;
    private readonly TimeProvider _clock;
    private readonly HttpClient _http;
    private readonly ConcurrentDictionary<string, CachedDocument> _cache = new();

    public GuardedClientMetadataSource(
        ClientMetadataOptions options,
        LoopbackAccess loopback,
        TimeProvider clock
    )
    {
        _options = options;
        _allowLoopback = loopback.Allowed;
        _loopbackOrigin = loopback.ClientMetadataOrigin;
        _clock = clock;
        _http = new HttpClient(
            new SocketsHttpHandler
            {
                AllowAutoRedirect = false,
                UseCookies = false,
                UseProxy = false,
                Credentials = null,
                PreAuthenticate = false,
                AutomaticDecompression = DecompressionMethods.All,
                PooledConnectionLifetime = TimeSpan.FromMinutes(2),
                ConnectCallback = (context, token) =>
                    PublicAddressConnector.ConnectAsync(context.DnsEndPoint, _allowLoopback, token),
            },
            disposeHandler: true
        )
        {
            Timeout = System.Threading.Timeout.InfiniteTimeSpan,
        };
    }

    public async Task<ClientMetadataOutcome> GetAsync(
        string clientId,
        CancellationToken cancellationToken = default
    )
    {
        if (ClientIdUrl.Parse(clientId, _options.AllowedHosts) is not { } url)
            return ClientMetadataOutcome.Failed(ClientMetadataFailure.ClientIdNotAllowed);

        var now = _clock.GetUtcNow();
        if (_cache.TryGetValue(clientId, out var kept) && kept.Until > now)
            return ClientMetadataOutcome.Found(kept.Document);

        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        deadline.CancelAfter(_options.Timeout);
        try
        {
            var target = ResolveTarget(url);
            using var request = new HttpRequestMessage(HttpMethod.Get, target);
            request.Headers.TryAddWithoutValidation("Accept", "application/json");
            request.Headers.TryAddWithoutValidation("User-Agent", "KungFoodOAuth/1.0");
            using var response = await _http.SendAsync(
                request,
                HttpCompletionOption.ResponseHeadersRead,
                deadline.Token
            );

            if (response.StatusCode != HttpStatusCode.OK)
                return ClientMetadataOutcome.Failed(ClientMetadataFailure.BadStatus);
            var type = response.Content.Headers.ContentType?.MediaType?.ToLowerInvariant();
            if (type is null || !(type == "application/json" || type.EndsWith("+json")))
                return ClientMetadataOutcome.Failed(
                    ClientMetadataFailure.DocumentRefused,
                    ClientMetadataProblem.NotAJsonObject
                );
            if (response.Content.Headers.ContentLength > ClientMetadataRules.MaxBytes)
                return ClientMetadataOutcome.Failed(ClientMetadataFailure.TooLarge);

            var body = await ReadAsync(response, deadline.Token);
            if (body is null)
                return ClientMetadataOutcome.Failed(ClientMetadataFailure.TooLarge);

            var reading = ClientMetadataRules.Read(clientId, body);
            if (reading.Document is not { } document)
                return ClientMetadataOutcome.Failed(
                    ClientMetadataFailure.DocumentRefused,
                    reading.Problem
                );

            CacheDocument(clientId, document, response, now);
            return ClientMetadataOutcome.Found(document);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return ClientMetadataOutcome.Failed(ClientMetadataFailure.TimedOut);
        }
        catch (Exception problem)
            when (problem
                    is HttpRequestException
                        or IOException
                        or SocketException
                        or System.Security.Authentication.AuthenticationException
                        or InvalidDataException
            )
        {
            return ClientMetadataOutcome.Failed(ClientMetadataFailure.Unreachable);
        }
    }

    public void Dispose() => _http.Dispose();

    private Uri ResolveTarget(Uri url) =>
        _allowLoopback && _loopbackOrigin is { Length: > 0 } origin
            ? new Uri(new Uri(origin), url.PathAndQuery)
            : url;

    private static async Task<byte[]?> ReadAsync(
        HttpResponseMessage response,
        CancellationToken cancellationToken
    )
    {
        await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
        using var body = new MemoryStream();
        var buffer = new byte[1024];
        int read;
        while ((read = await stream.ReadAsync(buffer, cancellationToken)) > 0)
        {
            if (body.Length + read > ClientMetadataRules.MaxBytes)
                return null;
            body.Write(buffer, 0, read);
        }

        return body.ToArray();
    }

    private void CacheDocument(
        string clientId,
        ClientMetadataDocument document,
        HttpResponseMessage response,
        DateTimeOffset now
    )
    {
        var control = response.Headers.CacheControl;
        var lifetime = control is { NoStore: true } or { NoCache: true }
            ? TimeSpan.Zero
            : control?.MaxAge ?? _options.DefaultCache;
        if (lifetime > _options.MaxCache)
            lifetime = _options.MaxCache;
        if (lifetime <= TimeSpan.Zero)
        {
            _cache.TryRemove(clientId, out _);
            return;
        }

        if (_cache.Count >= CacheLimit)
            foreach (var expired in _cache.Where(e => e.Value.Until <= now).ToList())
                _cache.TryRemove(expired.Key, out _);
        if (_cache.Count < CacheLimit)
            _cache[clientId] = new CachedDocument(document, now + lifetime);
    }
}
