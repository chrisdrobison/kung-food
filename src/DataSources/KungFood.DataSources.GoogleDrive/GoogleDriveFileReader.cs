using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using KungFood.Domain.Imports;
using KungFood.Repositories;

namespace KungFood.DataSources.GoogleDrive;

internal sealed class GoogleDriveFileReader : IDriveFileReader
{
    private const string GoogleDocType = "application/vnd.google-apps.document";
    private const string GoogleTypePrefix = "application/vnd.google-apps.";
    private const string DocxType =
        "application/vnd.openxmlformats-officedocument.wordprocessingml.document";
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(30);

    private readonly string _apiBase;
    private readonly HttpClient _http = new(
        new SocketsHttpHandler
        {
            AllowAutoRedirect = false,
            PooledConnectionLifetime = TimeSpan.FromMinutes(5),
        }
    )
    {
        Timeout = System.Threading.Timeout.InfiniteTimeSpan,
    };

    public GoogleDriveFileReader(string apiBase) => _apiBase = apiBase;

    public async Task<DriveFileOutcome> ReadAsync(
        string accessToken,
        string fileId,
        long maxBytes,
        CancellationToken cancellationToken = default
    )
    {
        if (!DriveFileIds.IsValid(fileId))
            return DriveFileOutcome.Failed(DriveFailure.NotFound);

        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        deadline.CancelAfter(Timeout);
        try
        {
            return await ReadWithinAsync(accessToken, fileId, maxBytes, deadline.Token);
        }
        catch (FormatException)
        {
            return DriveFileOutcome.Failed(DriveFailure.AccessExpired);
        }
        catch (Exception e) when (e is HttpRequestException or JsonException or IOException)
        {
            return DriveFileOutcome.Failed(DriveFailure.Unavailable);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return DriveFileOutcome.Failed(DriveFailure.Unavailable);
        }
    }

    private async Task<DriveFileOutcome> ReadWithinAsync(
        string accessToken,
        string fileId,
        long maxBytes,
        CancellationToken cancellationToken
    )
    {
        var id = Uri.EscapeDataString(fileId);
        using var metadataResponse = await SendAsync(
            accessToken,
            $"{_apiBase}/drive/v3/files/{id}?fields=id,name,mimeType,size&supportsAllDrives=true",
            cancellationToken
        );
        if (Refusal(metadataResponse.StatusCode) is { } refused)
            return DriveFileOutcome.Failed(refused);

        using var metadata = await JsonDocument.ParseAsync(
            await metadataResponse.Content.ReadAsStreamAsync(cancellationToken),
            cancellationToken: cancellationToken
        );
        var root = metadata.RootElement;
        var name = root.TryGetProperty("name", out var n) ? n.GetString() ?? "" : "";
        var mimeType = root.TryGetProperty("mimeType", out var m) ? m.GetString() : null;
        var declared =
            root.TryGetProperty("size", out var s) && long.TryParse(s.GetString(), out var size)
                ? size
                : (long?)null;

        if (mimeType == GoogleDocType)
        {
            var exported = await DownloadAsync(
                accessToken,
                $"{_apiBase}/drive/v3/files/{id}/export?mimeType={Uri.EscapeDataString(DocxType)}",
                maxBytes,
                exportOfADoc: true,
                cancellationToken
            );
            return exported.IsFailed
                ? exported
                : DriveFileOutcome.Read(new DriveFile(name + ".docx", exported.File.Content));
        }

        if (mimeType is not null && mimeType.StartsWith(GoogleTypePrefix, StringComparison.Ordinal))
            return DriveFileOutcome.Failed(DriveFailure.NotSupported);
        if (declared > maxBytes)
            return DriveFileOutcome.Failed(DriveFailure.TooLarge);

        var downloaded = await DownloadAsync(
            accessToken,
            $"{_apiBase}/drive/v3/files/{id}?alt=media&supportsAllDrives=true",
            maxBytes,
            exportOfADoc: false,
            cancellationToken
        );
        return downloaded.IsFailed
            ? downloaded
            : DriveFileOutcome.Read(new DriveFile(name, downloaded.File.Content));
    }

    private async Task<DriveFileOutcome> DownloadAsync(
        string accessToken,
        string url,
        long maxBytes,
        bool exportOfADoc,
        CancellationToken cancellationToken
    )
    {
        using var response = await SendAsync(accessToken, url, cancellationToken);
        if (exportOfADoc && response.StatusCode == HttpStatusCode.Forbidden)
        {
            var body = await response.Content.ReadAsStringAsync(cancellationToken);
            return DriveFileOutcome.Failed(
                body.Contains("exportSizeLimitExceeded", StringComparison.Ordinal)
                    ? DriveFailure.TooLarge
                    : DriveFailure.NotFound
            );
        }

        if (Refusal(response.StatusCode) is { } refused)
            return DriveFileOutcome.Failed(refused);
        if (response.Content.Headers.ContentLength > maxBytes)
            return DriveFileOutcome.Failed(DriveFailure.TooLarge);

        await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
        using var content = new MemoryStream();
        var buffer = new byte[81920];
        int read;
        while ((read = await stream.ReadAsync(buffer, cancellationToken)) > 0)
        {
            if (content.Length + read > maxBytes)
                return DriveFileOutcome.Failed(DriveFailure.TooLarge);
            content.Write(buffer, 0, read);
        }

        return DriveFileOutcome.Read(new DriveFile("", content.ToArray()));
    }

    private Task<HttpResponseMessage> SendAsync(
        string accessToken,
        string url,
        CancellationToken cancellationToken
    )
    {
        var request = new HttpRequestMessage(HttpMethod.Get, url);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        return _http.SendAsync(
            request,
            HttpCompletionOption.ResponseHeadersRead,
            cancellationToken
        );
    }

    private static DriveFailure? Refusal(HttpStatusCode status) =>
        status switch
        {
            HttpStatusCode.OK => null,
            HttpStatusCode.Unauthorized => DriveFailure.AccessExpired,
            HttpStatusCode.Forbidden or HttpStatusCode.NotFound => DriveFailure.NotFound,
            _ => DriveFailure.Unavailable,
        };
}
