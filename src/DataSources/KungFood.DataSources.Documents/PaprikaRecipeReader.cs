using System.IO.Compression;
using System.Text.Json;
using KungFood.Domain.Imports;
using KungFood.Repositories;

namespace KungFood.DataSources.Documents;

internal sealed class PaprikaRecipeReader : IPaprikaRecipeReader
{
    private static readonly JsonDocumentOptions Strict = new()
    {
        MaxDepth = PaprikaRules.JsonMaxDepth,
    };

    public PaprikaFileOutcome Read(byte[] content, bool withPhotos)
    {
        try
        {
            if (ImportFileTypes.Detect(content) != ImportFileKind.Paprika)
                return PaprikaFileOutcome.Failed(ImportFailure.Unreadable);

            if (content is [0x1F, 0x8B, ..])
                return ReadLone(content, withPhotos);

            using var zip = new ZipArchive(new MemoryStream(content), ZipArchiveMode.Read);
            var entries = zip
                .Entries.Where(entry =>
                    entry.Name.Length > 0
                    && entry.Name.EndsWith(
                        PaprikaRules.EntrySuffix,
                        StringComparison.OrdinalIgnoreCase
                    )
                )
                .ToList();
            if (entries.Count > PaprikaRules.MaxRecipes)
                return PaprikaFileOutcome.Failed(ImportFailure.TooManyRecipes);

            var budget = new UnpackBudget();
            List<PaprikaRecipe> recipes = [];
            List<SkippedEntry> skipped = [];
            foreach (var entry in entries)
            {
                var bytes = Unpack(entry, budget);
                var (recipe, reason) = bytes is null
                    ? (null, "It could not be unpacked.")
                    : Parse(bytes, withPhotos);
                if (recipe is not null)
                    recipes.Add(recipe);
                else
                    skipped.Add(new SkippedEntry(FormatEntryName(entry.Name), reason!));
            }

            return PaprikaFileOutcome.Read(recipes, skipped);
        }
        catch (UnpackLimitException)
        {
            return PaprikaFileOutcome.Failed(ImportFailure.TooLong);
        }
        catch (Exception failure) when (failure is not OutOfMemoryException)
        {
            return PaprikaFileOutcome.Failed(ImportFailure.Unreadable);
        }
    }

    private static PaprikaFileOutcome ReadLone(byte[] content, bool withPhotos)
    {
        var bytes = Gunzip(content, new UnpackBudget());
        var (recipe, _) = bytes is null ? (null, null) : Parse(bytes, withPhotos);
        return recipe is null
            ? PaprikaFileOutcome.Failed(ImportFailure.Unreadable)
            : PaprikaFileOutcome.Read([recipe], []);
    }

    private static string FormatEntryName(string name)
    {
        var shown = new string([
            .. name[..^PaprikaRules.EntrySuffix.Length].Where(c => !char.IsControl(c)),
        ]).Trim();
        if (shown.Length == 0)
            shown = "(no name)";
        return shown.Length > PaprikaRules.EntryNameShownMaxLength
            ? shown[..PaprikaRules.EntryNameShownMaxLength]
            : shown;
    }

    /// <summary>Unpacks an entry; null when damaged. Throws TooMuchException past a limit, refusing the file.</summary>
    private static byte[]? Unpack(ZipArchiveEntry entry, UnpackBudget budget)
    {
        byte[] stored;
        try
        {
            using var source = entry.Open();
            stored = Copy(source, entry.CompressedLength, budget);
        }
        catch (Exception damaged) when (damaged is InvalidDataException or NotSupportedException)
        {
            return null;
        }

        if (stored is not [0x1F, 0x8B, ..])
            return stored;

        return Gunzip(stored, budget);
    }

    private static byte[]? Gunzip(byte[] stored, UnpackBudget budget)
    {
        try
        {
            using var gzip = new GZipStream(new MemoryStream(stored), CompressionMode.Decompress);
            return Copy(gzip, stored.LongLength, budget);
        }
        catch (InvalidDataException)
        {
            return null;
        }
    }

    private static byte[] Copy(Stream source, long compressedLength, UnpackBudget budget)
    {
        using var content = new MemoryStream();
        var buffer = new byte[81920];
        int count;
        while ((count = source.Read(buffer, 0, buffer.Length)) > 0)
        {
            budget.Used += count;
            if (
                content.Length + count > PaprikaRules.EntryMaxBytes
                || budget.Used > PaprikaRules.TotalMaxBytes
            )
                throw new UnpackLimitException();
            content.Write(buffer, 0, count);
            if (
                content.Length > PaprikaRules.RatioFloorBytes
                && content.Length > PaprikaRules.CompressionRatioMax * Math.Max(1, compressedLength)
            )
                throw new UnpackLimitException();
        }

        return content.ToArray();
    }

    private static (PaprikaRecipe? Recipe, string? Reason) Parse(byte[] bytes, bool withPhotos)
    {
        var json = bytes.AsSpan();
        if (json.StartsWith<byte>([0xEF, 0xBB, 0xBF]))
            json = json[3..];

        JsonDocument document;
        try
        {
            document = JsonDocument.Parse(json.ToArray(), Strict);
        }
        catch (JsonException)
        {
            return (null, "It is not JSON text.");
        }

        using (document)
        {
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
                return (null, "It is not a recipe: its JSON is not an object.");
            if (ReadText(root, "name") is not { Length: > 0 } name || name.All(char.IsWhiteSpace))
                return (null, "It is not a recipe: it has no name.");

            return (
                new PaprikaRecipe(
                    name,
                    ReadText(root, "ingredients"),
                    ReadText(root, "directions"),
                    ReadText(root, "notes"),
                    ReadText(root, "description"),
                    ReadText(root, "servings"),
                    ReadText(root, "prep_time"),
                    ReadText(root, "cook_time"),
                    ReadText(root, "total_time"),
                    ReadText(root, "source"),
                    ReadText(root, "source_url"),
                    ReadCategories(root),
                    ReadText(root, "nutritional_info"),
                    withPhotos ? DecodePhoto(ReadText(root, "photo_data")) : null
                ),
                null
            );
        }
    }

    private static string? ReadText(JsonElement root, string field)
    {
        if (!root.TryGetProperty(field, out var value))
            return null;

        return value.ValueKind switch
        {
            JsonValueKind.String => value.GetString(),
            JsonValueKind.Number => value.GetRawText(),
            _ => null,
        };
    }

    private static IReadOnlyList<string> ReadCategories(JsonElement root)
    {
        if (!root.TryGetProperty("categories", out var value))
            return [];

        return value.ValueKind switch
        {
            JsonValueKind.Array =>
            [
                .. value
                    .EnumerateArray()
                    .Where(item => item.ValueKind == JsonValueKind.String)
                    .Select(item => item.GetString()!),
            ],
            JsonValueKind.String => [value.GetString()!],
            _ => [],
        };
    }

    private static byte[]? DecodePhoto(string? data)
    {
        if (string.IsNullOrWhiteSpace(data))
            return null;

        var comma = data.StartsWith("data:", StringComparison.OrdinalIgnoreCase)
            ? data.IndexOf(',')
            : -1;
        try
        {
            var decoded = Convert.FromBase64String(comma < 0 ? data : data[(comma + 1)..]);
            return decoded.Length == 0 ? null : decoded;
        }
        catch (FormatException)
        {
            return null;
        }
    }

    private sealed class UnpackBudget
    {
        public long Used { get; set; }
    }

    private sealed class UnpackLimitException : Exception;
}
