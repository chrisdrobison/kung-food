using System.IO.Compression;
using System.Text;

namespace KungFood.Testing;

/// <summary>Inputs built at run time that a processor must refuse without spending memory on them.</summary>
public static class HostileImages
{
    private static readonly uint[] CrcTable = BuildCrcTable();

    /// <summary>A PNG header that declares the size and carries no pixel data at all, a few dozen bytes long.</summary>
    public static byte[] CreateHeaderOnlyPng(int width, int height)
    {
        using var png = new MemoryStream();
        WriteSignatureAndHeader(png, width, height);
        WriteChunk(png, "IEND", []);
        return png.ToArray();
    }

    /// <summary>
    /// A valid 8-bit gray PNG of all zeros. It deflates about a thousand to one, so a few hundred kilobytes decode to hundreds
    /// of megabytes.
    /// </summary>
    public static byte[] CreateCompressiblePng(int width, int height)
    {
        using var png = new MemoryStream();
        WriteSignatureAndHeader(png, width, height);

        using var compressed = new MemoryStream();
        using (var zlib = new ZLibStream(compressed, CompressionLevel.Fastest, leaveOpen: true))
        {
            var row = new byte[width + 1];
            for (var y = 0; y < height; y++)
                zlib.Write(row);
        }

        WriteChunk(png, "IDAT", compressed.ToArray());
        WriteChunk(png, "IEND", []);
        return png.ToArray();
    }

    /// <summary>A 2 by 2 Windows bitmap: a real picture in a format the processor does not handle.</summary>
    public static byte[] CreateTinyBitmap()
    {
        using var bmp = new MemoryStream();
        using var writer = new BinaryWriter(bmp);
        writer.Write("BM"u8);
        writer.Write(70);
        writer.Write(0);
        writer.Write(54);
        writer.Write(40);
        writer.Write(2);
        writer.Write(2);
        writer.Write((short)1);
        writer.Write((short)24);
        writer.Write(0);
        writer.Write(16);
        writer.Write(2835);
        writer.Write(2835);
        writer.Write(0);
        writer.Write(0);
        writer.Write(new byte[16]);
        return bmp.ToArray();
    }

    internal static void WriteSignatureAndHeader(Stream png, int width, int height)
    {
        png.Write([0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A]);

        using var header = new MemoryStream();
        WriteBigEndian(header, width);
        WriteBigEndian(header, height);
        header.Write([8, 0, 0, 0, 0]);
        WriteChunk(png, "IHDR", header.ToArray());
    }

    internal static void WriteChunk(Stream png, string type, byte[] data)
    {
        var typeBytes = Encoding.ASCII.GetBytes(type);
        WriteBigEndian(png, data.Length);
        png.Write(typeBytes);
        png.Write(data);

        var crc = 0xFFFFFFFFu;
        foreach (var b in typeBytes.Concat(data))
            crc = CrcTable[(crc ^ b) & 0xFF] ^ (crc >> 8);
        WriteBigEndian(png, (int)(crc ^ 0xFFFFFFFFu));
    }

    private static void WriteBigEndian(Stream stream, int value)
    {
        Span<byte> bytes = stackalloc byte[4];
        System.Buffers.Binary.BinaryPrimitives.WriteInt32BigEndian(bytes, value);
        stream.Write(bytes);
    }

    private static uint[] BuildCrcTable()
    {
        var table = new uint[256];
        for (uint n = 0; n < 256; n++)
        {
            var c = n;
            for (var k = 0; k < 8; k++)
                c = (c & 1) != 0 ? 0xEDB88320u ^ (c >> 1) : c >> 1;
            table[n] = c;
        }

        return table;
    }
}
