using System.IO.Compression;
using System.Text;
using KungFood.Integration.Tests.Export;

namespace KungFood.Integration.Tests.Archives;

/// <summary>Zips the tests bring in, hand-made or downloaded.</summary>
internal static class ArchiveFiles
{
    public static readonly byte[] Manifest = Encoding.UTF8.GetBytes(
        """{"formatVersion":1,"exportedAt":"2026-12-07T09:00:00Z","household":"Test","counts":{"recipes":0}}"""
    );

    public static byte[] Zip(params (string Path, byte[] Bytes)[] entries)
    {
        using var buffer = new MemoryStream();
        using (var zip = new ZipArchive(buffer, ZipArchiveMode.Create, leaveOpen: true))
            foreach (var (path, bytes) in entries)
            {
                using var stream = zip.CreateEntry(path, CompressionLevel.Optimal).Open();
                stream.Write(bytes);
            }
        return buffer.ToArray();
    }

    public static byte[] Zip(ReadArchive archive) =>
        Zip([.. archive.Paths.Select(path => (path, archive.ReadBytes(path)))]);

    public static byte[] EncodeUtf8(string text) => Encoding.UTF8.GetBytes(text);
}
