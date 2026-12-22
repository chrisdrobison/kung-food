using System.Text.Json;
using KungFood.Domain.Imports;

namespace KungFood.DataSources.YtDlp;

/// <summary>Reads the two files yt-dlp writes. A file that is missing, too large or not what is expected throws.</summary>
internal static class YtDlpFiles
{
    private const long MaxBytes = 32 * 1024 * 1024;

    public static async Task<VideoInfo?> InfoAsync(string path, CancellationToken cancellationToken)
    {
        using var document = await ParseAsync(path, cancellationToken);
        var root = document.RootElement;
        if (TextOf(root, "title") is not { } title || string.IsNullOrWhiteSpace(title))
            return null;

        return new VideoInfo(
            title,
            TextOf(root, "channel") ?? TextOf(root, "uploader"),
            TextOf(root, "description") ?? "",
            TextOf(root, "thumbnail"),
            TextOf(root, "language"),
            KeysOf(root, "subtitles"),
            KeysOf(root, "automatic_captions")
        );
    }

    /// <summary>One line to a caption event, or null when the captions say nothing.</summary>
    public static async Task<string?> TranscriptAsync(
        string path,
        CancellationToken cancellationToken
    )
    {
        using var document = await ParseAsync(path, cancellationToken);
        var lines = new List<string>();
        foreach (var captionEvent in document.RootElement.GetProperty("events").EnumerateArray())
        {
            if (!captionEvent.TryGetProperty("segs", out var segments))
                continue;

            var line = ReadableText.Tidy(
                string.Concat(segments.EnumerateArray().Select(part => TextOf(part, "utf8")))
            );
            if (line.Length > 0)
                lines.Add(line);
        }

        return lines.Count == 0 ? null : string.Join('\n', lines);
    }

    private static async Task<JsonDocument> ParseAsync(
        string path,
        CancellationToken cancellationToken
    )
    {
        await using var file = File.OpenRead(path);
        if (file.Length > MaxBytes)
            throw new InvalidDataException($"yt-dlp wrote more than {MaxBytes} bytes.");
        return await JsonDocument.ParseAsync(file, cancellationToken: cancellationToken);
    }

    private static string? TextOf(JsonElement element, string name) =>
        element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;

    private static IReadOnlyList<string> KeysOf(JsonElement element, string name) =>
        element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.Object
            ? [.. value.EnumerateObject().Select(property => property.Name)]
            : [];
}
