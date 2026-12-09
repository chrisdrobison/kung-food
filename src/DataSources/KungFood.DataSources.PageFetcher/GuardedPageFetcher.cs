using System.Net;
using System.Net.Http.Headers;
using System.Net.Sockets;
using System.Text;
using KungFood.Domain.Imports;
using KungFood.Repositories;

namespace KungFood.DataSources.PageFetcher;

/// <summary>
/// Fetches a public page and nothing else. The address is checked on the IP the socket connects to, redirects are followed by
/// hand and each hop is checked again, and size, time, content type and robots.txt are enforced here ([ADR 0020](../../../doc/decisions/0020-guarded-page-fetch.md)).
/// </summary>
internal sealed class GuardedPageFetcher : IPageFetcher, IDisposable
{
    private const int RobotsMaxBytes = 512 * 1024;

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
    private readonly HttpClient _http;
    private readonly string _productToken;
    private readonly Wanted _pageKind;

    public GuardedPageFetcher(PageFetcherOptions options)
    {
        _options = options;
        _pageKind = new Wanted(
            "text/html, application/xhtml+xml",
            type => type is not null && HtmlTypes.Contains(type),
            ImportFailure.NotAWebPage,
            options.MaxBytes
        );
        _productToken = options.UserAgent.Split('/')[0];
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
            await CheckRobotsAsync(current, cancellationToken);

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
                await ReadBodyAsync(
                    response,
                    wanted.MaxBytes,
                    ImportFailure.TooLarge,
                    cancellationToken
                ),
                current,
                mediaType,
                response.Content.Headers.ContentType?.CharSet?.Trim('"')
            );
        }
    }

    private async Task CheckRobotsAsync(Uri page, CancellationToken cancellationToken)
    {
        var robots = await ReadRobotsAsync(new Uri(page, "/robots.txt"), cancellationToken);
        if (robots is not null && !robots.Allows(page.PathAndQuery))
            throw new PageFetchException(ImportFailure.NotAllowedByRobots);
    }

    // A robots.txt that is missing, unreadable or slow allows the fetch; one that answers from a blocked address does not.
    private async Task<RobotsRules?> ReadRobotsAsync(Uri url, CancellationToken cancellationToken)
    {
        using var shortDeadline = CancellationTokenSource.CreateLinkedTokenSource(
            cancellationToken
        );
        shortDeadline.CancelAfter(_options.Timeout / 4);
        try
        {
            var current = url;
            for (var redirects = 0; ; redirects++)
            {
                CheckFetchable(current);
                using var response = await SendAsync(
                    current,
                    _pageKind.Accept,
                    shortDeadline.Token
                );
                if (IsRedirect(response.StatusCode))
                {
                    if (redirects >= _options.MaxRedirects)
                        return null;
                    current = RedirectTarget(current, response);
                    continue;
                }

                if (!response.IsSuccessStatusCode)
                    return null;

                var body = await ReadBodyAsync(response, RobotsMaxBytes, null, shortDeadline.Token);
                return RobotsRules.Parse(Encoding.UTF8.GetString(body), _productToken);
            }
        }
        catch (PageFetchException refused) when (refused.Failure != ImportFailure.BlockedAddress)
        {
            return null;
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return null;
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
        ImportFailure? overLimit,
        CancellationToken cancellationToken
    )
    {
        if (response.Content.Headers.ContentLength > limit && overLimit is { } declared)
            throw new PageFetchException(declared);

        try
        {
            await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
            using var body = new MemoryStream();
            var buffer = new byte[16 * 1024];
            int read;
            while ((read = await stream.ReadAsync(buffer, cancellationToken)) > 0)
            {
                if (body.Length + read > limit)
                {
                    if (overLimit is { } exceeded)
                        throw new PageFetchException(exceeded);
                    body.Write(buffer, 0, (int)(limit - body.Length));
                    break;
                }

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
        var onLoopback = _options.AllowLoopbackForTests && IsLoopbackHost(url);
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
        AddressPolicy.IsPublic(address)
        || (_options.AllowLoopbackForTests && AddressPolicy.IsLoopback(address));

    // Checks the address the socket will actually use, after name resolution, so a name that resolves somewhere else cannot get past.
    private async ValueTask<Stream> ConnectAsync(
        SocketsHttpConnectionContext context,
        CancellationToken cancellationToken
    )
    {
        var host = context.DnsEndPoint.Host;
        var addresses = await Dns.GetHostAddressesAsync(host, cancellationToken);
        if (addresses.Length == 0 || addresses.Any(a => !Allowed(a)))
            throw new BlockedAddressException();

        Exception? last = null;
        foreach (var address in addresses)
        {
            var socket = new Socket(address.AddressFamily, SocketType.Stream, ProtocolType.Tcp)
            {
                NoDelay = true,
            };
            try
            {
                await socket.ConnectAsync(
                    new IPEndPoint(address, context.DnsEndPoint.Port),
                    cancellationToken
                );
                return new NetworkStream(socket, ownsSocket: true);
            }
            catch (SocketException problem)
            {
                socket.Dispose();
                last = problem;
            }
        }

        throw last!;
    }

    private static bool IsBlocked(Exception problem)
    {
        for (var inner = problem; inner is not null; inner = inner.InnerException)
            if (inner is BlockedAddressException)
                return true;
        return false;
    }
}
