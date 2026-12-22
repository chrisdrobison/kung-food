namespace KungFood.Application.Export;

/// <summary>One file of an archive. <paramref name="Open"/> opens its content when the entry is written; the writer disposes the stream.</summary>
/// <param name="Path">Where the file goes in the archive, with forward slashes and no leading slash.</param>
/// <param name="Compress">False for content that is already compressed, such as a photo.</param>
public sealed record ArchiveEntry(
    string Path,
    DateTimeOffset LastModified,
    Func<CancellationToken, ValueTask<Stream>> Open,
    bool Compress = true
)
{
    public static ArchiveEntry FromBytes(
        string path,
        DateTimeOffset lastModified,
        byte[] content,
        bool compress = true
    ) =>
        new(
            path,
            lastModified,
            _ => ValueTask.FromResult<Stream>(new MemoryStream(content, writable: false)),
            compress
        );
}
