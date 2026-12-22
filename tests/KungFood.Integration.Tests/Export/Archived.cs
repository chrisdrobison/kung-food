using System.Text.Json;
using KungFood.Application.Export;

namespace KungFood.Integration.Tests.Export;

/// <summary>An archive read to the end: entries in order with their bytes.</summary>
internal sealed class Archived
{
    private readonly List<(string Path, byte[] Bytes)> _entries = [];

    public string FileName { get; private init; } = "";

    public IReadOnlyList<string> Paths => [.. _entries.Select(e => e.Path)];

    public static async Task<Archived> ReadAsync(HouseholdArchive archive)
    {
        var read = new Archived { FileName = archive.FileName };
        await foreach (var entry in archive.Entries)
        {
            await using var content = await entry.Open(CancellationToken.None);
            using var buffer = new MemoryStream();
            await content.CopyToAsync(buffer);
            read._entries.Add((entry.Path, buffer.ToArray()));
        }
        return read;
    }

    public byte[] Bytes(string path) => _entries.Single(e => e.Path == path).Bytes;

    public string Text(string path) => System.Text.Encoding.UTF8.GetString(Bytes(path));

    public JsonElement Json(string path) => JsonDocument.Parse(Bytes(path)).RootElement;
}
