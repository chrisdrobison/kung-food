using System.IO.Compression;

namespace KungFood.Testing;

/// <summary>Pictures a test makes for itself, so that a test which scripts what happens to a picture owns its bytes.</summary>
public static class GeneratedPictures
{
    /// <summary>A gray PNG of the size. Each call makes different bytes (the first pixels are a fresh id), so no two tests share a picture.</summary>
    public static byte[] CreatePng(int width, int height)
    {
        if (width < 16)
            throw new ArgumentOutOfRangeException(
                nameof(width),
                "A picture holds its id in the first 16 pixels."
            );

        using var png = new MemoryStream();
        HostileImages.WriteSignatureAndHeader(png, width, height);

        using var compressed = new MemoryStream();
        using (var zlib = new ZLibStream(compressed, CompressionLevel.Fastest, leaveOpen: true))
        {
            var id = Guid.NewGuid().ToByteArray();
            var row = new byte[width + 1];
            id.CopyTo(row, 1);
            zlib.Write(row);
            var blank = new byte[width + 1];
            for (var y = 1; y < height; y++)
                zlib.Write(blank);
        }

        HostileImages.WriteChunk(png, "IDAT", compressed.ToArray());
        HostileImages.WriteChunk(png, "IEND", []);
        return png.ToArray();
    }
}
