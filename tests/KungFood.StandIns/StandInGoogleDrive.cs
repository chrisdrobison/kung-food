using System.Collections.Concurrent;
using System.Net;
using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace KungFood.StandIns;

// The part of Drive's v3 API the importer reads: a file's metadata, a Google Doc's export and a file's bytes with alt=media.
// It accepts one bearer token and answers 401 to any other; a test adds the files, and the Docs, Sheets and failures it needs, by id.
// Every request is recorded, so a test can say which calls reached it.
public sealed class StandInGoogleDrive : IAsyncDisposable
{
    public const string ApiKey = "stand-in-picker-key";
    public const string AppId = "123456789012";

    public const string Token = "stand-in-drive-token";

    public const string DocType = "application/vnd.google-apps.document";
    public const string SheetType = "application/vnd.google-apps.spreadsheet";
    public const string DocxType =
        "application/vnd.openxmlformats-officedocument.wordprocessingml.document";

    private readonly ConcurrentDictionary<string, DriveEntry> _files = new();
    private readonly ConcurrentQueue<RecordedDriveRequest> _requests = new();
    private WebApplication? _app;

    public string ApiBase { get; private set; } = "";

    public IReadOnlyList<RecordedDriveRequest> Requests => [.. _requests];

    public static async Task<StandInGoogleDrive> StartAsync()
    {
        var drive = new StandInGoogleDrive();
        await drive.StartListeningAsync();
        return drive;
    }

    // A Google Doc: its metadata names it, and its export is the given Word file.
    public string AddDoc(string name, byte[] exportedDocx) =>
        Add(new DriveEntry(name, DocType, exportedDocx, exportedDocx.Length, null));

    // A file kept as it is. It declares its length as its size unless a test says another.
    public string AddFile(
        string name,
        string mimeType,
        byte[] content,
        long? declaredSize = null
    ) => Add(new DriveEntry(name, mimeType, content, declaredSize ?? content.Length, null));

    // A file that declares no size and sends this many bytes.
    public string AddEndlessFile(string name, string mimeType, long bytes) =>
        Add(new DriveEntry(name, mimeType, [], null, null) { StreamedBytes = bytes });

    public string AddSheet(string name) => Add(new DriveEntry(name, SheetType, [], null, null));

    // A file whose every call answers this status.
    public string AddFailing(HttpStatusCode status) =>
        Add(new DriveEntry("failing", "application/pdf", [], null, status));

    // A Google Doc Google will not export, because it is too large.
    public string AddUnexportableDoc(string name) =>
        Add(new DriveEntry(name, DocType, [], null, null) { ExportTooLarge = true });

    public IReadOnlyList<RecordedDriveRequest> RequestsFor(string id) =>
        [.. _requests.Where(request => request.Path.Contains($"/files/{id}"))];

    private string Add(DriveEntry entry)
    {
        var id = Guid.NewGuid().ToString("N");
        _files[id] = entry;
        return id;
    }

    private async Task StartListeningAsync()
    {
        var builder = WebApplication.CreateSlimBuilder();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Logging.ClearProviders();
        var app = builder.Build();
        app.MapGet("/drive/v3/files/{id}", (HttpContext context, string id) =>
            Read(context, id, false)
        );
        app.MapGet("/drive/v3/files/{id}/export", (HttpContext context, string id) =>
            Read(context, id, true)
        );
        await app.StartAsync();
        ApiBase = app
            .Services.GetRequiredService<IServer>()
            .Features.Get<IServerAddressesFeature>()!
            .Addresses.Single()
            .TrimEnd('/');
        _app = app;
    }

    private async Task Read(HttpContext context, string id, bool export)
    {
        var request = context.Request;
        var authorization = request.Headers.Authorization.ToString();
        _requests.Enqueue(
            new RecordedDriveRequest(request.Path + request.QueryString, authorization)
        );
        var response = context.Response;
        if (authorization != $"Bearer {Token}")
        {
            response.StatusCode = StatusCodes.Status401Unauthorized;
            return;
        }

        if (!_files.TryGetValue(id, out var entry))
        {
            response.StatusCode = StatusCodes.Status404NotFound;
            return;
        }

        if (entry.Failure is { } failure)
        {
            response.StatusCode = (int)failure;
            return;
        }

        if (export)
        {
            if (entry.MimeType != DocType || request.Query["mimeType"] != DocxType)
            {
                response.StatusCode = StatusCodes.Status400BadRequest;
                return;
            }

            if (entry.ExportTooLarge)
            {
                response.StatusCode = StatusCodes.Status403Forbidden;
                response.ContentType = "application/json";
                await response.WriteAsync(
                    """{"error":{"code":403,"errors":[{"reason":"exportSizeLimitExceeded"}]}}"""
                );
                return;
            }

            response.ContentType = DocxType;
            await response.Body.WriteAsync(entry.Content);
            return;
        }

        if (request.Query["alt"] == "media")
        {
            response.ContentType = entry.MimeType;
            if (entry.StreamedBytes is { } streamed)
            {
                var chunk = new byte[64 * 1024];
                for (long sent = 0; sent < streamed; sent += chunk.Length)
                    await response.Body.WriteAsync(
                        chunk.AsMemory(0, (int)Math.Min(chunk.Length, streamed - sent))
                    );
                return;
            }

            await response.Body.WriteAsync(entry.Content);
            return;
        }

        response.ContentType = "application/json";
        await response.WriteAsync(
            JsonSerializer.Serialize(
                entry.DeclaredSize is { } size
                    ? (object)
                        new
                        {
                            id,
                            name = entry.Name,
                            mimeType = entry.MimeType,
                            size = size.ToString(),
                        }
                    : new
                    {
                        id,
                        name = entry.Name,
                        mimeType = entry.MimeType,
                    }
            )
        );
    }

    public async ValueTask DisposeAsync()
    {
        if (_app is not null)
            await _app.DisposeAsync();
    }

    private sealed record DriveEntry(
        string Name,
        string MimeType,
        byte[] Content,
        long? DeclaredSize,
        HttpStatusCode? Failure
    )
    {
        public long? StreamedBytes { get; init; }

        public bool ExportTooLarge { get; init; }
    }
}
