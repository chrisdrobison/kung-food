using System.Text;
using KungFood.Domain.Images;
using KungFood.Domain.Imports;
using KungFood.Testing;

namespace KungFood.Imaging.Tests;

/// <summary>An import sends a model an upright, metadata-free JPEG within the scan edge.</summary>
public class PreparingPicturesForAModel
{
    private static readonly ImageVariantRequest Request = new(
        ImageVariantFormat.Jpeg,
        ImportRules.ScanMaxEdge,
        ImportRules.ScanJpegQuality
    );

    private static async Task<byte[]> PrepareForModelAsync(byte[] source)
    {
        var outcome = await ImagingHost.CreateProcessor().WriteVariantsAsync(source, [Request]);
        await Assert.That(outcome.IsRefused).IsFalse();
        return outcome.Value![0].Content;
    }

    /// <summary>Inserts an Exif location segment after the start-of-image marker.</summary>
    private static byte[] WithLocation(byte[] jpeg)
    {
        var payload = Encoding.ASCII.GetBytes(
            "Exif\0\0II*\0\bGPSLatitude 48.8584 GPSLongitude 2.2945"
        );
        var segment = new byte[]
        {
            0xFF,
            0xE1,
            (byte)((payload.Length + 2) >> 8),
            (byte)(payload.Length + 2),
        };
        return [.. jpeg[..2], .. segment, .. payload, .. jpeg[2..]];
    }

    [Test]
    public async Task A_photo_with_a_location_comes_out_as_a_jpeg_with_no_metadata()
    {
        var source = WithLocation(ImageFixtures.Read("photo-12mp.jpg"));
        await Assert.That(Encoding.Latin1.GetString(source).Contains("GPSLatitude")).IsTrue();

        var prepared = await PrepareForModelAsync(source);

        var text = Encoding.Latin1.GetString(prepared);
        await Assert.That(prepared.AsSpan().StartsWith(new byte[] { 0xFF, 0xD8, 0xFF })).IsTrue();
        await Assert.That(text.Contains("GPS")).IsFalse();
        await Assert.That(text.Contains("Exif")).IsFalse();
    }

    [Test]
    [Arguments("photo-12mp.jpg")]
    [Arguments("heic-12mp.heic")]
    [Arguments("rotated-6-12mp.jpg")]
    public async Task A_large_photo_is_capped_at_the_scan_edge_and_made_upright(string fixture)
    {
        var processor = ImagingHost.CreateProcessor();
        var source = processor.ReadFacts(ImageFixtures.Read(fixture)).Value!;

        var prepared = await PrepareForModelAsync(ImageFixtures.Read(fixture));

        var facts = processor.ReadFacts(prepared).Value!;
        await Assert.That(facts.Format).IsEqualTo(ImageFormat.Jpeg);
        await Assert.That(facts.Orientation).IsEqualTo(ImageOrientation.TopLeft);
        await Assert.That(Math.Max(facts.Width, facts.Height)).IsEqualTo(ImportRules.ScanMaxEdge);
        await Assert
            .That(facts.Width > facts.Height)
            .IsEqualTo(source.DisplayWidth > source.DisplayHeight);
    }

    [Test]
    public async Task A_small_picture_is_not_enlarged()
    {
        var processor = ImagingHost.CreateProcessor();
        var small = await processor.WriteVariantsAsync(
            ImageFixtures.Read("photo-12mp.jpg"),
            [new ImageVariantRequest(ImageVariantFormat.Jpeg, 800, 80)]
        );

        var prepared = await PrepareForModelAsync(small.Value![0].Content);

        var facts = processor.ReadFacts(prepared).Value!;
        await Assert.That(Math.Max(facts.Width, facts.Height)).IsEqualTo(800);
    }
}
