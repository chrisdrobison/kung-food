using System.Text;
using KungFood.Domain.Images;
using KungFood.Domain.RecipePhotos;
using KungFood.Testing;

namespace KungFood.Imaging.Tests;

// The variants a recipe's photo gets, made the way the background step makes them: every planned width in AVIF and WebP.
public class MakingRecipePhotoVariants
{
    private static readonly byte[] Location = Encoding.ASCII.GetBytes(
        "Exif\0\0II*\0\bGPSLatitude 48.8584 GPSLongitude 2.2945"
    );

    private static byte[] WithLocation(byte[] jpeg)
    {
        var segment = new byte[]
        {
            0xFF,
            0xE1,
            (byte)((Location.Length + 2) >> 8),
            (byte)(Location.Length + 2),
        };
        return [.. jpeg[..2], .. segment, .. Location, .. jpeg[2..]];
    }

    private static async Task<
        IReadOnlyList<(int Edge, ImageVariantFormat Format, ImageFacts Facts, byte[] Bytes)>
    > AllAsync(byte[] source, int longest)
    {
        var made = new List<(int, ImageVariantFormat, ImageFacts, byte[])>();
        foreach (var edge in RecipePhotoRules.EdgesFor(longest))
        foreach (var format in new[] { ImageVariantFormat.Avif, ImageVariantFormat.WebP })
        {
            using var written = new MemoryStream();
            var outcome = await ImagingHost
                .Processor()
                .WriteVariantAsync(
                    new MemoryStream(source),
                    written,
                    new ImageVariantRequest(
                        format,
                        edge,
                        format == ImageVariantFormat.Avif
                            ? RecipePhotoRules.AvifQuality
                            : RecipePhotoRules.WebPQuality
                    )
                );
            await Assert.That(outcome.IsRefused).IsFalse();
            made.Add((edge, format, outcome.Value!, written.ToArray()));
        }

        return made;
    }

    [Test]
    public async Task A_portrait_heic_taken_sideways_gets_upright_variants_never_wider_than_asked()
    {
        var source = ImageFixtures.Read("heic-portrait-rotated.heic");
        var stored = (
            await ImagingHost.Processor().ReadFactsAsync(new MemoryStream(source))
        ).Value!;

        var variants = await AllAsync(source, Math.Max(stored.DisplayWidth, stored.DisplayHeight));

        await Assert.That(stored.DisplayHeight).IsGreaterThan(stored.DisplayWidth);
        await Assert
            .That(variants.Select(v => v.Edge).Distinct())
            .IsEquivalentTo([320, 640, 1280, 1920]);
        foreach (var (edge, format, facts, _) in variants)
        {
            await Assert.That(facts.Height).IsEqualTo(edge).Because($"{edge} {format}");
            await Assert.That(facts.Width).IsLessThan(facts.Height);
            await Assert.That(facts.Orientation).IsEqualTo(ImageOrientation.TopLeft);
        }
    }

    [Test]
    public async Task No_variant_carries_the_location_of_a_photo_that_had_one()
    {
        var source = WithLocation(ImageFixtures.Read("photo-12mp.jpg"));
        await Assert.That(Encoding.Latin1.GetString(source).Contains("GPSLatitude")).IsTrue();

        var variants = await AllAsync(source, 4032);

        await Assert.That(variants.Count).IsEqualTo(8);
        foreach (var (edge, format, _, bytes) in variants)
        {
            var text = Encoding.Latin1.GetString(bytes);
            foreach (var marker in new[] { "GPS", "Exif", "xmp", "XMP", "2.2945" })
                await Assert
                    .That(text.Contains(marker))
                    .IsFalse()
                    .Because($"{edge} {format} holds {marker}");
        }
    }

    [Test]
    public async Task A_photo_that_is_smaller_than_the_largest_width_is_not_enlarged_to_it()
    {
        var source = ImageFixtures.Read("orientation-1.jpg");

        var variants = await AllAsync(source, 960);

        await Assert.That(variants.Select(v => v.Edge).Distinct()).IsEquivalentTo([320, 640, 1280]);
        var covering = variants
            .Where(v => v.Edge == 1280)
            .Select(v => (v.Facts.Width, v.Facts.Height));
        await Assert.That(covering).IsEquivalentTo([(960, 720), (960, 720)]);
    }
}
