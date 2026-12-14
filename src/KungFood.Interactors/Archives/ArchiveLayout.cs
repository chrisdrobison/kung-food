using System.IO.Compression;

namespace KungFood.Interactors.Archives;

/// <summary>The entries of an archive's upload that ADR 0042's layout reads, found by name. Everything else in the zip is left unread.</summary>
internal sealed class ArchiveLayout(
    ZipArchive zip,
    ZipArchiveEntry manifest,
    ZipArchiveEntry? cookbooks,
    IReadOnlyList<ZipArchiveEntry> recipes,
    IReadOnlyDictionary<string, ZipArchiveEntry> photos,
    IReadOnlyDictionary<string, ZipArchiveEntry> cookLogs
) : IAsyncDisposable
{
    public ZipArchiveEntry Manifest { get; } = manifest;

    public ZipArchiveEntry? Cookbooks { get; } = cookbooks;

    public IReadOnlyList<ZipArchiveEntry> Recipes { get; } = recipes;

    public IReadOnlyDictionary<string, ZipArchiveEntry> Photos { get; } = photos;

    public IReadOnlyDictionary<string, ZipArchiveEntry> CookLogs { get; } = cookLogs;

    public IEnumerable<ZipArchiveEntry> Readable =>
        [
            Manifest,
            .. Cookbooks is null ? [] : new[] { Cookbooks },
            .. Recipes,
            .. Photos.Values,
            .. CookLogs.Values,
        ];

    public ValueTask DisposeAsync() => zip.DisposeAsync();
}
