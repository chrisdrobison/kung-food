using System.Net;
using System.Net.Http.Headers;
using System.Net.Sockets;
using KungFood.Domain.Imports;
using KungFood.Repositories;

namespace KungFood.DataSources.PageFetcher;

/// <summary>
/// Fetches a public page and nothing else. The address is checked on the IP the socket connects to, redirects are followed by
/// hand and each hop is checked again, and size, time and content type are enforced here ([ADR 0020](../../../doc/decisions/0020-guarded-page-fetch.md)).
/// </summary>
internal sealed class GuardedPageFetcher : IPageFetcher, IDisposable
{
    private static readonly string[] HtmlTypes = ["text/html", "application/xhtml+xml"];

    private static readonly string[] OctetTypes =
    [
        "application/octet-stream",
        "binary/octet-stream",
    ];

    // What one kind of fetch wants: its Accept header, the media types it takes, the failure for any other and its size limit.
    private sealed record Wanted(
        string Accept,
        Func<string?, bool> Accepts,
        ImportFailure WrongType,
        long MaxBytes
    );

    private sealed record Got(byte[] Body, Uri FinalUrl, string? MediaType, string? Charset);

    private readonly PageFetcherOptions _options;
    private readonly bool _allowLoopback;
    private readonly HttpClient _http;
    private readonly Wanted _pageKind;

    public GuardedPageFetcher(PageFetcherOptions options, LoopbackAccess loopback)
    {
        _options = options;
        _allowLoopback = loopback.Allowed;
        _pageKind = new Wanted(
            "text/html, application/xhtml+xml",
            type => type is not null && HtmlTypes.Contains(type),
            ImportFailure.NotAWebPage,
            options.MaxBytes
        );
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
                ConnectCallback = ConnectAsync,
            },
            disposeHandler: true
        )
        {
            Timeout = System.Threading.Timeout.InfiniteTimeSpan,
        };
    }

    public async Task<PageFetchOutcome> FetchAsync(
        Uri url,
        CancellationToken cancellationToken = default
    )
    {
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        deadline.CancelAfter(_options.Timeout);
        try
        {
            var got = await GetAsync(url, _pageKind, deadline.Token);
            return PageFetchOutcome.Fetched(
                new FetchedPage(got.Body, got.FinalUrl, got.MediaType!, got.Charset)
            );
        }
        catch (PageFetchException refused)
        {
            return PageFetchOutcome.Failed(refused.Failure);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return PageFetchOutcome.Failed(ImportFailure.TimedOut);
        }
    }

    public async Task<ImageFetchOutcome> FetchImageAsync(
        Uri url,
        CancellationToken cancellationToken = default
    )
    {
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        deadline.CancelAfter(_options.ImageTimeout);
        try
        {
            var got = await GetAsync(
                url,
                new Wanted(
                    "image/*",
                    type => type is null || type.StartsWith("image/") || OctetTypes.Contains(type),
                    ImportFailure.NotAWebPage,
                    _options.ImageMaxBytes
                ),
                deadline.Token
            );
            return ImageFetchOutcome.Fetched(
                new FetchedImage(got.Body, got.FinalUrl, got.MediaType)
            );
        }
        catch (PageFetchException refused)
        {
            return ImageFetchOutcome.Failed(refused.Failure);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return ImageFetchOutcome.Failed(ImportFailure.TimedOut);
        }
    }

    public void Dispose() => _http.Dispose();

    private async Task<Got> GetAsync(Uri url, Wanted wanted, CancellationToken cancellationToken)
    {
        var current = url;
        for (var redirects = 0; ; redirects++)
        {
            CheckFetchable(current);

            using var response = await SendAsync(current, wanted.Accept, cancellationToken);
            if (IsRedirect(response.StatusCode))
            {
                if (redirects >= _options.MaxRedirects)
                    throw new PageFetchException(ImportFailure.Unreachable);
                current = RedirectTarget(current, response);
                continue;
            }

            if (!response.IsSuccessStatusCode)
                throw new PageFetchException(ImportFailure.BadStatus);

            var mediaType = response.Content.Headers.ContentType?.MediaType?.ToLowerInvariant();
            if (!wanted.Accepts(mediaType))
                throw new PageFetchException(wanted.WrongType);

            return new Got(
                await ReadBodyAsync(response, wanted.MaxBytes, cancellationToken),
                current,
                mediaType,
                response.Content.Headers.ContentType?.CharSet?.Trim('"')
            );
        }
    }

    private async Task<HttpResponseMessage> SendAsync(
        Uri url,
        string accept,
        CancellationToken cancellationToken
    )
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, url);
        request.Headers.TryAddWithoutValidation("User-Agent", _options.UserAgent);
        request.Headers.TryAddWithoutValidation("Accept", accept);
        try
        {
            return await _http.SendAsync(
                request,
                HttpCompletionOption.ResponseHeadersRead,
                cancellationToken
            );
        }
        catch (Exception problem)
            when (problem
                    is HttpRequestException
                        or IOException
                        or SocketException
                        or System.Security.Authentication.AuthenticationException
            )
        {
            throw new PageFetchException(
                IsBlocked(problem) ? ImportFailure.BlockedAddress : ImportFailure.Unreachable
            );
        }
    }

    // The body is read in chunks and counted as it arrives, so a missing or false Content-Length cannot get past the limit.
    private static async Task<byte[]> ReadBodyAsync(
        HttpResponseMessage response,
        long limit,
        CancellationToken cancellationToken
    )
    {
        if (response.Content.Headers.ContentLength > limit)
            throw new PageFetchException(ImportFailure.TooLarge);

        try
        {
            await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
            using var body = new MemoryStream();
            var buffer = new byte[16 * 1024];
            int read;
            while ((read = await stream.ReadAsync(buffer, cancellationToken)) > 0)
            {
                if (body.Length + read > limit)
                    throw new PageFetchException(ImportFailure.TooLarge);

                body.Write(buffer, 0, read);
            }

            return body.ToArray();
        }
        catch (Exception problem)
            when (problem is HttpRequestException or IOException or InvalidDataException)
        {
            throw new PageFetchException(ImportFailure.Unreachable);
        }
    }

    private static bool IsRedirect(HttpStatusCode status) =>
        status
            is HttpStatusCode.MovedPermanently
                or HttpStatusCode.Found
                or HttpStatusCode.SeeOther
                or HttpStatusCode.TemporaryRedirect
                or HttpStatusCode.PermanentRedirect;

    private static Uri RedirectTarget(Uri from, HttpResponseMessage response)
    {
        try
        {
            return response.Headers.Location is { } location
                ? new Uri(from, location)
                : throw new PageFetchException(ImportFailure.BadStatus);
        }
        catch (Exception problem) when (problem is UriFormatException or InvalidOperationException)
        {
            throw new PageFetchException(ImportFailure.BadStatus);
        }
    }

    // Scheme, user-info and port are checked on every hop. An address written as an IP is checked here too; a name is checked when it connects.
    private void CheckFetchable(Uri url)
    {
        var onLoopback = _allowLoopback && IsLoopbackHost(url);
        if (
            url.Scheme is not ("http" or "https")
            || url.UserInfo.Length > 0
            || url.HostNameType is UriHostNameType.Unknown or UriHostNameType.Basic
            || !(url.IsDefaultPort || onLoopback)
            || (IPAddress.TryParse(url.DnsSafeHost, out var literal) && !Allowed(literal))
        )
            throw new PageFetchException(ImportFailure.BlockedAddress);
    }

    private static bool IsLoopbackHost(Uri url) =>
        url.DnsSafeHost.Equals("localhost", StringComparison.OrdinalIgnoreCase)
        || (IPAddress.TryParse(url.DnsSafeHost, out var ip) && AddressPolicy.IsLoopback(ip));

    private bool Allowed(IPAddress address) =>
        AddressPolicy.IsPublic(address) || (_allowLoopback && AddressPolicy.IsLoopback(address));

    private ValueTask<Stream> ConnectAsync(
        SocketsHttpConnectionContext context,
        CancellationToken cancellationToken
    ) => PublicAddresses.ConnectAsync(context.DnsEndPoint, _allowLoopback, cancellationToken);

    private static bool IsBlocked(Exception problem) => PublicAddresses.IsBlocked(problem);
}
