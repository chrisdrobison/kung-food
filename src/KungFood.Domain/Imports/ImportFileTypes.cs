using System.IO.Compression;
using System.Text.Json;

namespace KungFood.Domain.Imports;

/// <summary>What an uploaded file is, judged by its bytes and never by its name or the type the browser gave.</summary>
public static class ImportFileTypes
{
    public const string PdfContentType = "application/pdf";

    public const string DocxContentType =
        "application/vnd.openxmlformats-officedocument.wordprocessingml.document";

    public const string PaprikaContentType = "application/x-paprikarecipes";

    /// <summary>The snapshot of one recipe chosen from a Paprika file: that recipe as JSON.</summary>
    public const string PaprikaEntryContentType = "application/json";

    /// <summary>The snapshot of a video read by <c>IVideoReader</c>: a <see cref="Video"/> as JSON.</summary>
    public const string VideoContentType = "application/vnd.kungfood.video+json";

    public const string JpegContentType = "image/jpeg";

    public const string PngContentType = "image/png";

    public const string HeicContentType = "image/heic";

    private static readonly string[] HeicBrands = ["heic", "heix", "heim", "heis", "hevc", "hevx"];

    /// <summary>A Word file has a few dozen parts; a zip with more is not read.</summary>
    public const int DocxMaxEntries = 1000;

    private static readonly byte[] LegacyOfficeHeader =
    [
        0xD0,
        0xCF,
        0x11,
        0xE0,
        0xA1,
        0xB1,
        0x1A,
        0xE1,
    ];

    /// <summary>A PDF starts with <c>%PDF-</c>; a Word file is a zip with a content-types part and <c>word/document.xml</c>; a Paprika export is a zip with a <c>.paprikarecipe</c> entry and no Word document, and a lone <c>.paprikarecipe</c> is a gzip of one recipe's JSON with a name. Null for anything else.</summary>
    public static ImportFileKind? Detect(byte[] content)
    {
        if (content.AsSpan().StartsWith("%PDF-"u8))
            return ImportFileKind.Pdf;
        if (content.AsSpan().StartsWith(new byte[] { 0xFF, 0xD8, 0xFF }))
            return ImportFileKind.Jpeg;
        if (
            content
                .AsSpan()
                .StartsWith(new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A })
        )
            return ImportFileKind.Png;
        if (IsHeic(content))
            return ImportFileKind.Heic;

        if (IsDocx(content))
            return ImportFileKind.Docx;

        return IsPaprika(content) || IsLonePaprika(content) ? ImportFileKind.Paprika : null;
    }

    /// <summary>True for the binary header of a Word 97-2003 <c>.doc</c> file (and other old Office files).</summary>
    public static bool IsLegacyOffice(byte[] content) =>
        content.AsSpan().StartsWith(LegacyOfficeHeader);

    public static string ContentTypeOf(ImportFileKind kind) =>
        kind switch
        {
            ImportFileKind.Pdf => PdfContentType,
            ImportFileKind.Jpeg => JpegContentType,
            ImportFileKind.Png => PngContentType,
            ImportFileKind.Heic => HeicContentType,
            ImportFileKind.Paprika => PaprikaContentType,
            _ => DocxContentType,
        };

    /// <summary>True for a photo or a picture of a page: a file only a model can read.</summary>
    public static bool IsPicture(this ImportFileKind kind) =>
        kind is ImportFileKind.Jpeg or ImportFileKind.Png or ImportFileKind.Heic;

    public static ImportFileKind? KindOf(string contentType) =>
        contentType switch
        {
            PdfContentType => ImportFileKind.Pdf,
            DocxContentType => ImportFileKind.Docx,
            JpegContentType => ImportFileKind.Jpeg,
            PngContentType => ImportFileKind.Png,
            HeicContentType => ImportFileKind.Heic,
            PaprikaContentType => ImportFileKind.Paprika,
            _ => null,
        };

    /// <summary>The name the member's file arrived with, made safe to keep and show: no folders, no control characters, trimmed, at most <see cref="ImportRules.FileNameMaxLength"/> characters with its extension kept. A blank name becomes <c>recipe</c> with the kind's extension.</summary>
    public static string CleanName(string? name, ImportFileKind kind)
    {
        var extension = kind switch
        {
            ImportFileKind.Pdf => ".pdf",
            ImportFileKind.Jpeg => ".jpg",
            ImportFileKind.Png => ".png",
            ImportFileKind.Heic => ".heic",
            ImportFileKind.Paprika => ".paprikarecipes",
            _ => ".docx",
        };
        var last = (name ?? "").Split('/', '\\')[^1];
        var clean = string.Concat(last.Where(c => !char.IsControl(c))).Trim();
        if (clean.Length == 0 || clean is "." or "..")
            return "recipe" + extension;
        if (clean.Length <= ImportRules.FileNameMaxLength)
            return clean;

        var dot = clean.LastIndexOf('.');
        var tail = dot > 0 && clean.Length - dot <= 10 ? clean[dot..] : "";
        return clean[..(ImportRules.FileNameMaxLength - tail.Length)].TrimEnd() + tail;
    }

    // An ISO base media file: a size, "ftyp", a major brand, then compatible brands. AVIF shares the box and is not HEIC.
    private static bool IsHeic(byte[] content)
    {
        if (content.Length < 16 || !content.AsSpan(4, 4).SequenceEqual("ftyp"u8))
            return false;

        var size = (content[0] << 24) | (content[1] << 16) | (content[2] << 8) | content[3];
        var end = size >= 16 && size <= content.Length ? size : Math.Min(content.Length, 64);
        var major = System.Text.Encoding.ASCII.GetString(content, 8, 4);
        if (HeicBrands.Contains(major))
            return true;
        if (major is not ("mif1" or "msf1"))
            return false;

        for (var at = 16; at + 4 <= end; at += 4)
            if (HeicBrands.Contains(System.Text.Encoding.ASCII.GetString(content, at, 4)))
                return true;
        return false;
    }

    private static bool IsDocx(byte[] content)
    {
        if (!content.AsSpan().StartsWith("PK\u0003\u0004"u8))
            return false;
        if (EntryCount(content) is not { } count || count > DocxMaxEntries)
            return false;

        try
        {
            using var zip = new ZipArchive(new MemoryStream(content), ZipArchiveMode.Read);
            var names = zip
                .Entries.Select(entry => entry.FullName)
                .ToHashSet(StringComparer.Ordinal);
            return names.Contains("[Content_Types].xml") && names.Contains("word/document.xml");
        }
        catch (Exception failure) when (failure is InvalidDataException or NotSupportedException)
        {
            return false;
        }
    }

    private static bool IsPaprika(byte[] content)
    {
        if (!content.AsSpan().StartsWith("PK\u0003\u0004"u8))
            return false;
        if (EntryCount(content) is not { } count || count > PaprikaRules.ZipMaxEntries)
            return false;

        try
        {
            using var zip = new ZipArchive(new MemoryStream(content), ZipArchiveMode.Read);
            return zip.Entries.Any(entry =>
                    entry.FullName.EndsWith(
                        PaprikaRules.EntrySuffix,
                        StringComparison.OrdinalIgnoreCase
                    )
                ) && !zip.Entries.Any(entry => entry.FullName == "word/document.xml");
        }
        catch (Exception failure) when (failure is InvalidDataException or NotSupportedException)
        {
            return false;
        }
    }

    private static bool IsLonePaprika(byte[] content)
    {
        if (!content.AsSpan().StartsWith(new byte[] { 0x1F, 0x8B }))
            return false;

        try
        {
            using var gzip = new GZipStream(new MemoryStream(content), CompressionMode.Decompress);
            using var json = new MemoryStream();
            var buffer = new byte[81920];
            int count;
            while ((count = gzip.Read(buffer, 0, buffer.Length)) > 0)
            {
                if (
                    json.Length + count > PaprikaRules.EntryMaxBytes
                    || (
                        json.Length + count > PaprikaRules.RatioFloorBytes
                        && json.Length + count > PaprikaRules.CompressionRatioMax * content.Length
                    )
                )
                    return false;
                json.Write(buffer, 0, count);
            }

            var bytes = json.GetBuffer().AsSpan(0, (int)json.Length);
            if (bytes.StartsWith<byte>([0xEF, 0xBB, 0xBF]))
                bytes = bytes[3..];
            using var document = JsonDocument.Parse(
                bytes.ToArray(),
                new JsonDocumentOptions { MaxDepth = PaprikaRules.JsonMaxDepth }
            );
            return document.RootElement is { ValueKind: JsonValueKind.Object } root
                && root.TryGetProperty("name", out var name)
                && name.ValueKind == JsonValueKind.String
                && !string.IsNullOrWhiteSpace(name.GetString());
        }
        catch (Exception failure) when (failure is InvalidDataException or JsonException)
        {
            return false;
        }
    }

    // Read before the zip is opened, so that a zip of a million tiny entries is never listed. Null for a zip64 file or one with no end record.
    private static int? EntryCount(byte[] content)
    {
        var floor = Math.Max(0, content.Length - 22 - ushort.MaxValue);
        for (var at = content.Length - 22; at >= floor; at--)
        {
            if (
                content[at] == 0x50
                && content[at + 1] == 0x4B
                && content[at + 2] == 5
                && content[at + 3] == 6
            )
            {
                var count = content[at + 10] | (content[at + 11] << 8);
                return count == ushort.MaxValue ? null : count;
            }
        }

        return null;
    }
}
