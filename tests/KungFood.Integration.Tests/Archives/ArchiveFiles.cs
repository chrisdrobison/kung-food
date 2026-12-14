using System.IO.Compression;
using System.Text;
using KungFood.Integration.Tests.Export;

namespace KungFood.Integration.Tests.Archives;

// Zips the tests bring in: made by hand, or from an archive that Download everything produced.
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

    public static byte[] Zip(Archived archive) =>
        Zip([.. archive.Paths.Select(path => (path, archive.Bytes(path)))]);

    public static byte[] Text(string text) => Encoding.UTF8.GetBytes(text);
}
