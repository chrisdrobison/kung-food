using System.Text.Json;
using KungFood.Application.Export;

namespace KungFood.Integration.Tests.Export;

/// <summary>An archive read to the end: entries in order with their bytes.</summary>
internal sealed class ReadArchive
{
    private readonly List<(string Path, byte[] Bytes)> _entries = [];

    public string FileName { get; private init; } = "";

    public IReadOnlyList<string> Paths => [.. _entries.Select(e => e.Path)];

    public static async Task<ReadArchive> ReadAsync(HouseholdArchive archive)
    {
        var read = new ReadArchive { FileName = archive.FileName };
        await foreach (var entry in archive.Entries)
        {
            await using var content = await entry.Open(CancellationToken.None);
            using var buffer = new MemoryStream();
            await content.CopyToAsync(buffer);
            read._entries.Add((entry.Path, buffer.ToArray()));
        }
        return read;
    }

    public byte[] ReadBytes(string path) => _entries.Single(e => e.Path == path).Bytes;

    public string ReadText(string path) => System.Text.Encoding.UTF8.GetString(ReadBytes(path));

    public JsonElement ReadJson(string path) => JsonDocument.Parse(ReadBytes(path)).RootElement;
}
