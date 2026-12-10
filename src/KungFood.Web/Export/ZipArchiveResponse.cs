using System.IO.Compression;
using KungFood.Application.Export;

namespace KungFood.Web.Export;

/// <summary>
/// Writes an archive's entries into a zip on the response body as they are produced. Every write is asynchronous, so Kestrel's ban on
/// synchronous IO holds, and the zip is never held whole: an entry is read, copied into the response and disposed before the next is asked for.
/// </summary>
internal static class ZipArchiveResponse
{
    public const string ContentType = "application/zip";

    public static async Task WriteAsync(
        HttpResponse response,
        HouseholdArchive archive,
        CancellationToken cancellationToken
    )
    {
        response.ContentType = ContentType;
        response.Headers.ContentDisposition = $"attachment; filename=\"{archive.FileName}\"";
        response.Headers.CacheControl = "no-store";
        response.Headers.XContentTypeOptions = "nosniff";

        await using var zip = await ZipArchive.CreateAsync(
            response.Body,
            ZipArchiveMode.Create,
            leaveOpen: true,
            entryNameEncoding: null,
            cancellationToken
        );
        await foreach (var entry in archive.Entries.WithCancellation(cancellationToken))
        {
            var made = zip.CreateEntry(
                entry.Path,
                entry.Compress ? CompressionLevel.Optimal : CompressionLevel.NoCompression
            );
            made.LastWriteTime = entry.LastModified;

            await using var content = await entry.Open(cancellationToken);
            await using var target = await made.OpenAsync(cancellationToken);
            await content.CopyToAsync(target, cancellationToken);
        }
    }
}
