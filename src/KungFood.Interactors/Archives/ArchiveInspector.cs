using System.IO.Compression;
using System.Text.Json;
using KungFood.Domain.Archives;

namespace KungFood.Interactors.Archives;

/// <summary>Opens an upload as a zip and checks it against the guards that can be judged from its directory and its manifest. See ADR 0043.</summary>
internal static class ArchiveInspector
{
    private static readonly JsonDocumentOptions Strict = new() { MaxDepth = 16 };

    /// <summary>The layout of the archive. Throws <see cref="ArchiveGuardException"/> when the upload is not an archive that can be brought in.</summary>
    public static async Task<ArchiveLayout> OpenAsync(
        byte[] content,
        CancellationToken cancellationToken
    )
    {
        if (content.Length == 0)
            throw new ArchiveGuardException(ArchiveProblem.Empty);
        if (content.LongLength > ArchiveRules.UploadMaxBytes)
            throw new ArchiveGuardException(ArchiveProblem.TooLarge);
        if (content.Length < 4 || content[0] != (byte)'P' || content[1] != (byte)'K')
            throw new ArchiveGuardException(ArchiveProblem.NotAZip);

        ZipArchive zip;
        try
        {
            zip = await ZipArchive.CreateAsync(
                new MemoryStream(content, writable: false),
                ZipArchiveMode.Read,
                leaveOpen: false,
                entryNameEncoding: null,
                cancellationToken
            );
        }
        catch (Exception damaged) when (damaged is InvalidDataException or IOException)
        {
            throw new ArchiveGuardException(ArchiveProblem.NotAZip);
        }

        try
        {
            var layout = Classify(zip);
            await CheckManifestAsync(layout.Manifest, cancellationToken);
            return layout;
        }
        catch
        {
            await zip.DisposeAsync();
            throw;
        }
    }

    private static ArchiveLayout Classify(ZipArchive zip)
    {
        var entries = zip.Entries;
        if (entries.Count > ArchiveRules.EntryCountMax)
            throw new ArchiveGuardException(ArchiveProblem.TooManyEntries);

        long declared = 0;
        ZipArchiveEntry? manifest = null;
        ZipArchiveEntry? cookbooks = null;
        List<ZipArchiveEntry> recipes = [];
        Dictionary<string, ZipArchiveEntry> photos = new(StringComparer.Ordinal);
        Dictionary<string, ZipArchiveEntry> cookLogs = new(StringComparer.Ordinal);
        foreach (var entry in entries)
        {
            var name = entry.FullName;
            if (!ArchiveEntryName.IsSafe(name))
                throw new ArchiveGuardException(ArchiveProblem.UnsafeEntryName);
            if (entry.Length > ArchiveRules.EntryMaxBytes)
                throw new ArchiveGuardException(ArchiveProblem.EntryTooLarge);
            declared += entry.Length;
            if (declared > ArchiveRules.TotalMaxBytes)
                throw new ArchiveGuardException(ArchiveProblem.TooMuchData);

            if (ArchiveEntryName.IsManifest(name))
                manifest = TakeOnlyOne(manifest, entry);
            else if (ArchiveEntryName.IsCookbooks(name))
                cookbooks = TakeOnlyOne(cookbooks, entry);
            else if (ArchiveEntryName.IsRecipe(name))
                recipes.Add(entry);
            else if (ArchiveEntryName.IsPhoto(name) && !photos.TryAdd(name, entry))
                throw new ArchiveGuardException(ArchiveProblem.DuplicateEntry);
            else if (ArchiveEntryName.IsCookLog(name) && !cookLogs.TryAdd(name, entry))
                throw new ArchiveGuardException(ArchiveProblem.DuplicateEntry);
        }

        if (
            recipes.Select(r => r.FullName).Distinct(StringComparer.Ordinal).Count()
            != recipes.Count
        )
            throw new ArchiveGuardException(ArchiveProblem.DuplicateEntry);
        return manifest is null
            ? throw new ArchiveGuardException(ArchiveProblem.NotAKungFoodArchive)
            : new ArchiveLayout(zip, manifest, cookbooks, recipes, photos, cookLogs);

        static ZipArchiveEntry TakeOnlyOne(ZipArchiveEntry? held, ZipArchiveEntry entry) =>
            held is null ? entry : throw new ArchiveGuardException(ArchiveProblem.DuplicateEntry);
    }

    private static async Task CheckManifestAsync(
        ZipArchiveEntry manifest,
        CancellationToken cancellationToken
    )
    {
        var bytes = await ArchiveEntryReader.ReadAsync(
            manifest,
            new UnpackBudget(),
            cancellationToken
        );
        try
        {
            using var document = JsonDocument.Parse(bytes, Strict);
            var root = document.RootElement;
            if (
                root.ValueKind == JsonValueKind.Object
                && root.TryGetProperty("formatVersion", out var version)
                && version.ValueKind == JsonValueKind.Number
                && version.TryGetInt32(out var number)
                && number == 1
                && root.TryGetProperty("counts", out var counts)
                && counts.ValueKind == JsonValueKind.Object
            )
                return;
        }
        catch (JsonException) { }
        throw new ArchiveGuardException(ArchiveProblem.NotAKungFoodArchive);
    }
}
