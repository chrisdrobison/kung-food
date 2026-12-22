using System.Text.Json;
using KungFood.Domain.Imports;

namespace KungFood.DataSources.YtDlp;

/// <summary>Reads the information and captions files yt-dlp writes. Throws for a file that is missing, too large or not in the expected form.</summary>
internal static class YtDlpFiles
{
    private const long MaxBytes = 32 * 1024 * 1024;

    /// <summary>Reads the information file, or returns null when it gives the video no title.</summary>
    public static async Task<VideoInfo?> ReadInfoAsync(
        string path,
        CancellationToken cancellationToken
    )
    {
        using var document = await ParseAsync(path, cancellationToken);
        var root = document.RootElement;
        if (GetText(root, "title") is not { } title || string.IsNullOrWhiteSpace(title))
            return null;

        return new VideoInfo(
            title,
            GetText(root, "channel") ?? GetText(root, "uploader"),
            GetText(root, "description") ?? "",
            GetText(root, "thumbnail"),
            GetText(root, "language"),
            GetKeys(root, "subtitles"),
            GetKeys(root, "automatic_captions")
        );
    }

    /// <summary>Reads the captions file into one line of text for each caption event, or returns null when no event has text.</summary>
    public static async Task<string?> ReadTranscriptAsync(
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
                string.Concat(segments.EnumerateArray().Select(part => GetText(part, "utf8")))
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

    private static string? GetText(JsonElement element, string name) =>
        element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;

    private static IReadOnlyList<string> GetKeys(JsonElement element, string name) =>
        element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.Object
            ? [.. value.EnumerateObject().Select(property => property.Name)]
            : [];
}
