using System.Diagnostics;
using KungFood.Domain.Images;
using KungFood.Repositories;

namespace KungFood.Testing;

/// <summary>
/// What every <see cref="IImageProcessor"/> does with real photos and hostile files. A subclass supplies the processor and an independent
/// decoder.
/// </summary>
public abstract class ImageProcessorContract
{
    // Largest difference in any channel between the mean colours of the 4 by 4 grid cells of a variant and of its source.
    // Lossy coding and resampling move these by a few levels; a wrong rotation or mirror moves them by tens.
    private const double Tolerance = 12;

    protected abstract IImageProcessor CreateProcessor();

    /// <summary>Decodes a picture to RGB exactly as stored, applying no orientation and no colour conversion.</summary>
    protected abstract Raster Decode(byte[] encoded);

    private static readonly Lazy<byte[]> DeclaredOnly = new(() =>
        HostileImages.CreateHeaderOnlyPng(100_000, 100_000)
    );

    private static readonly Lazy<byte[]> Compressible = new(() =>
        HostileImages.CreateCompressiblePng(16_000, 16_000)
    );

    private async Task<(ImageFacts Facts, byte[] Bytes)> CreateVariant(
        string fixture,
        ImageVariantFormat format,
        int maxEdge,
        int quality = 70
    )
    {
        var outcome = await CreateProcessor()
            .WriteVariantsAsync(
                ImageFixtures.Read(fixture),
                [new ImageVariantRequest(format, maxEdge, quality)]
            );

        await Assert
            .That(outcome.IsRefused)
            .IsFalse()
            .Because($"{fixture} was refused: {outcome.Refusal}");
        return (outcome.Value![0].Facts, outcome.Value[0].Content);
    }

    private static (int Width, int Height) ComputeFittedSize(int width, int height, int maxEdge)
    {
        var scale = Math.Min(1.0, (double)maxEdge / Math.Max(width, height));
        return ((int)Math.Round(width * scale), (int)Math.Round(height * scale));
    }

    private static async Task AssertSize(ImageFacts facts, int width, int height)
    {
        await Assert.That(Math.Abs(facts.Width - width)).IsLessThanOrEqualTo(1);
        await Assert.That(Math.Abs(facts.Height - height)).IsLessThanOrEqualTo(1);
    }

    private double[] ReadSourceGrid(string fixture, ImageOrientation orientation) =>
        Decode(ImageFixtures.Read(fixture))
            .CreateThumbnail(256)
            .ApplyOrientation(orientation)
            .ComputeColourGrid();

    [Test]
    [Arguments("photo-12mp.jpg", ImageFormat.Jpeg, 4032, 3024, ImageOrientation.TopLeft)]
    [Arguments("rotated-6-12mp.jpg", ImageFormat.Jpeg, 4000, 3000, ImageOrientation.RightTop)]
    [Arguments("orientation-1.jpg", ImageFormat.Jpeg, 960, 720, ImageOrientation.TopLeft)]
    [Arguments("orientation-2.jpg", ImageFormat.Jpeg, 960, 720, ImageOrientation.TopRight)]
    [Arguments("orientation-3.jpg", ImageFormat.Jpeg, 960, 720, ImageOrientation.BottomRight)]
    [Arguments("orientation-4.jpg", ImageFormat.Jpeg, 960, 720, ImageOrientation.BottomLeft)]
    [Arguments("orientation-5.jpg", ImageFormat.Jpeg, 960, 720, ImageOrientation.LeftTop)]
    [Arguments("orientation-6.jpg", ImageFormat.Jpeg, 960, 720, ImageOrientation.RightTop)]
    [Arguments("orientation-7.jpg", ImageFormat.Jpeg, 960, 720, ImageOrientation.RightBottom)]
    [Arguments("orientation-8.jpg", ImageFormat.Jpeg, 960, 720, ImageOrientation.LeftBottom)]
    [Arguments("portrait-24mp.jpg", ImageFormat.Jpeg, 4337, 5760, ImageOrientation.TopLeft)]
    [Arguments("heic-landscape.heic", ImageFormat.Heic, 2016, 1512, ImageOrientation.TopLeft)]
    [Arguments("heic-portrait.heic", ImageFormat.Heic, 1536, 2040, ImageOrientation.TopLeft)]
    [Arguments(
        "heic-portrait-rotated.heic",
        ImageFormat.Heic,
        2040,
        1536,
        ImageOrientation.RightTop
    )]
    [Arguments("heic-12mp.heic", ImageFormat.Heic, 4032, 3024, ImageOrientation.TopLeft)]
    [Arguments("wide-gamut-p3.jpg", ImageFormat.Jpeg, 1200, 900, ImageOrientation.TopLeft)]
    public async Task The_facts_of_a_photo_are_its_format_stored_size_and_orientation(
        string fixture,
        ImageFormat format,
        int width,
        int height,
        ImageOrientation orientation
    )
    {
        var outcome = CreateProcessor().ReadFacts(ImageFixtures.Read(fixture));

        await Assert.That(outcome.IsRefused).IsFalse();
        await Assert
            .That(outcome.Value)
            .IsEqualTo(new ImageFacts(format, width, height, orientation));
    }

    [Test]
    [Arguments("photo-12mp.jpg")]
    [Arguments("rotated-6-12mp.jpg")]
    [Arguments("portrait-24mp.jpg")]
    [Arguments("heic-landscape.heic")]
    [Arguments("heic-portrait.heic")]
    [Arguments("heic-portrait-rotated.heic")]
    [Arguments("heic-12mp.heic")]
    [Arguments("wide-gamut-p3.jpg")]
    [Arguments("orientation-5.jpg")]
    public async Task Every_fixture_becomes_an_AVIF_and_a_WebP_at_its_upright_size(string fixture)
    {
        var facts = CreateProcessor().ReadFacts(ImageFixtures.Read(fixture)).Value!;
        var (width, height) = ComputeFittedSize(facts.DisplayWidth, facts.DisplayHeight, 640);

        foreach (var format in Enum.GetValues<ImageVariantFormat>())
        {
            var (written, _) = await CreateVariant(fixture, format, 640);
            await AssertSize(written, width, height);
        }
    }

    [Test]
    public async Task The_eight_orientations_of_the_fixture_look_different_so_the_next_tests_can_tell_a_wrong_turn()
    {
        var grids = Enumerable
            .Range(1, 8)
            .Select(n => ReadSourceGrid("orientation-1.jpg", (ImageOrientation)n))
            .ToArray();

        for (var a = 0; a < 8; a++)
        {
            for (var b = a + 1; b < 8; b++)
            {
                await Assert
                    .That(Raster.MeasureDistance(grids[a], grids[b]))
                    .IsGreaterThan(Tolerance * 2)
                    .Because($"orientations {a + 1} and {b + 1} cannot be told apart");
            }
        }
    }

    [Test]
    [Arguments(1)]
    [Arguments(2)]
    [Arguments(3)]
    [Arguments(4)]
    [Arguments(5)]
    [Arguments(6)]
    [Arguments(7)]
    [Arguments(8)]
    public async Task A_jpeg_with_an_exif_orientation_comes_out_upright(int exif)
    {
        var orientation = (ImageOrientation)exif;
        var expected = ReadSourceGrid($"orientation-{exif}.jpg", orientation);
        var transposes = exif >= 5;

        foreach (var format in Enum.GetValues<ImageVariantFormat>())
        {
            var (facts, bytes) = await CreateVariant($"orientation-{exif}.jpg", format, 480);

            await AssertSize(facts, transposes ? 360 : 480, transposes ? 480 : 360);
            await Assert.That(facts.Orientation).IsEqualTo(ImageOrientation.TopLeft);
            await Assert
                .That(Raster.MeasureDistance(expected, Decode(bytes).ComputeColourGrid()))
                .IsLessThan(Tolerance)
                .Because($"{format} variant of orientation {exif} is not upright");
        }
    }

    [Test]
    public async Task A_large_jpeg_stored_landscape_with_orientation_6_comes_out_portrait_and_upright()
    {
        var expected = ReadSourceGrid("rotated-6-12mp.jpg", ImageOrientation.RightTop);

        foreach (var format in Enum.GetValues<ImageVariantFormat>())
        {
            var (facts, bytes) = await CreateVariant("rotated-6-12mp.jpg", format, 800);

            await AssertSize(facts, 600, 800);
            await Assert
                .That(Raster.MeasureDistance(expected, Decode(bytes).ComputeColourGrid()))
                .IsLessThan(Tolerance)
                .Because($"{format} variant is not upright");
        }
    }

    [Test]
    [Arguments("heic-landscape.heic", "photo-12mp.jpg")]
    [Arguments("heic-portrait.heic", "portrait-1536.jpg")]
    [Arguments("heic-portrait-rotated.heic", "portrait-1536.jpg")]
    [Arguments("heic-12mp.heic", "photo-12mp.jpg")]
    public async Task A_heic_comes_out_looking_like_the_upright_photo_it_was_made_from(
        string heic,
        string original
    )
    {
        var reference = Decode(ImageFixtures.Read(original));
        var expected = reference.CreateThumbnail(256).ComputeColourGrid();
        var (width, height) = ComputeFittedSize(reference.Width, reference.Height, 800);

        foreach (var format in Enum.GetValues<ImageVariantFormat>())
        {
            var (facts, bytes) = await CreateVariant(heic, format, 800);

            await AssertSize(facts, width, height);
            await Assert
                .That(Raster.MeasureDistance(expected, Decode(bytes).ComputeColourGrid()))
                .IsLessThan(Tolerance)
                .Because($"{format} variant of {heic} is not upright");
        }
    }

    [Test]
    public async Task A_display_P3_photo_is_converted_to_srgb_and_carries_no_profile()
    {
        var srgb = ReadSourceGrid("wide-gamut-srgb.jpg", ImageOrientation.TopLeft);
        var stored = Decode(ImageFixtures.Read("wide-gamut-p3.jpg"));

        await Assert
            .That(Raster.MeasureDistance(srgb, stored.CreateThumbnail(256).ComputeColourGrid()))
            .IsGreaterThan(Tolerance / 2)
            .Because("the P3 fixture must differ from sRGB as stored, or this test proves nothing");

        foreach (var format in Enum.GetValues<ImageVariantFormat>())
        {
            var (_, bytes) = await CreateVariant("wide-gamut-p3.jpg", format, 600);
            var variant = Decode(bytes);

            await Assert.That(variant.CarriesColourProfile).IsFalse();
            await Assert
                .That(Raster.MeasureDistance(srgb, variant.ComputeColourGrid()))
                .IsLessThan(Tolerance / 2)
                .Because($"{format} variant was not converted to sRGB");
        }
    }

    [Test]
    [Arguments(320)]
    [Arguments(640)]
    [Arguments(1280)]
    [Arguments(1920)]
    public async Task A_variant_has_the_maximum_edge_on_its_longest_side_and_the_same_proportions(
        int maxEdge
    )
    {
        foreach (var format in Enum.GetValues<ImageVariantFormat>())
        {
            var (facts, _) = await CreateVariant("photo-12mp.jpg", format, maxEdge);

            await Assert.That(facts.Width).IsEqualTo(maxEdge);
            await Assert
                .That(Math.Abs(facts.Height - maxEdge * 3024 / 4032))
                .IsLessThanOrEqualTo(1);
        }
    }

    [Test]
    public async Task One_call_makes_every_requested_variant_in_the_order_asked()
    {
        ImageVariantRequest[] requests =
        [
            new(ImageVariantFormat.Avif, 1920, 70),
            new(ImageVariantFormat.WebP, 320, 70),
            new(ImageVariantFormat.Jpeg, 1280, 70),
            new(ImageVariantFormat.Avif, 640, 70),
        ];
        ImageFormat[] formats =
        [
            ImageFormat.Avif,
            ImageFormat.WebP,
            ImageFormat.Jpeg,
            ImageFormat.Avif,
        ];

        var outcome = await CreateProcessor()
            .WriteVariantsAsync(ImageFixtures.Read("photo-12mp.jpg"), requests);

        await Assert.That(outcome.IsRefused).IsFalse().Because($"{outcome.Refusal}");
        var variants = outcome.Value!;
        await Assert.That(variants.Count).IsEqualTo(requests.Length);
        for (var i = 0; i < requests.Length; i++)
        {
            await Assert.That(variants[i].Facts.Format).IsEqualTo(formats[i]);
            await Assert.That(variants[i].Facts.Width).IsEqualTo(requests[i].MaxEdge);
            await Assert.That(variants[i].Content.Length).IsGreaterThan(0);
        }
    }

    [Test]
    public async Task A_picture_smaller_than_the_maximum_edge_is_never_enlarged()
    {
        foreach (var format in Enum.GetValues<ImageVariantFormat>())
        {
            var (facts, _) = await CreateVariant("orientation-1.jpg", format, 5000);

            await Assert.That(facts.Width).IsEqualTo(960);
            await Assert.That(facts.Height).IsEqualTo(720);
        }
    }

    [Test]
    public async Task A_lower_quality_makes_a_smaller_file()
    {
        foreach (var format in Enum.GetValues<ImageVariantFormat>())
        {
            var (_, low) = await CreateVariant("photo-12mp.jpg", format, 640, 30);
            var (_, high) = await CreateVariant("photo-12mp.jpg", format, 640, 90);

            await Assert.That(low.Length).IsLessThan(high.Length);
        }
    }

    [Test]
    public async Task A_variant_reads_back_as_the_format_and_size_that_was_written()
    {
        var expectations = new[]
        {
            (ImageVariantFormat.Avif, ImageFormat.Avif),
            (ImageVariantFormat.WebP, ImageFormat.WebP),
            (ImageVariantFormat.Jpeg, ImageFormat.Jpeg),
        };

        foreach (var (variant, format) in expectations)
        {
            var (written, bytes) = await CreateVariant("photo-12mp.jpg", variant, 640);
            var read = CreateProcessor().ReadFacts(bytes);
            var decoded = Decode(bytes);

            await Assert.That(written.Format).IsEqualTo(format);
            await Assert.That(read.Value).IsEqualTo(written);
            await Assert.That(decoded.Width).IsEqualTo(written.Width);
            await Assert.That(decoded.Height).IsEqualTo(written.Height);
        }
    }

    [Test]
    [Arguments("rotated-6-12mp.jpg", "rotated-6-12mp.jpg", ImageOrientation.RightTop)]
    [Arguments("heic-portrait-rotated.heic", "portrait-1536.jpg", ImageOrientation.TopLeft)]
    [Arguments("heic-landscape.heic", "photo-12mp.jpg", ImageOrientation.TopLeft)]
    public async Task A_preview_is_a_small_upright_copy_as_plain_pixels(
        string fixture,
        string reference,
        ImageOrientation referenceOrientation
    )
    {
        var expected = ReadSourceGrid(reference, referenceOrientation);

        var outcome = CreateProcessor().ReadPreview(ImageFixtures.Read(fixture), 32);

        await Assert.That(outcome.IsRefused).IsFalse().Because($"{fixture}: {outcome.Refusal}");
        var preview = outcome.Value!;
        await Assert.That(Math.Max(preview.Width, preview.Height)).IsEqualTo(32);
        await Assert.That(preview.Rgb.Length).IsEqualTo(preview.Width * preview.Height * 3);
        var facts = CreateProcessor().ReadFacts(ImageFixtures.Read(fixture)).Value!;
        await Assert
            .That(preview.Width < preview.Height)
            .IsEqualTo(facts.DisplayWidth < facts.DisplayHeight);
        await Assert
            .That(
                Raster.MeasureDistance(
                    expected,
                    new Raster(preview.Width, preview.Height, preview.Rgb).ComputeColourGrid()
                )
            )
            .IsLessThan(Tolerance)
            .Because($"the preview of {fixture} is not upright");
    }

    [Test]
    public async Task A_preview_of_a_picture_smaller_than_the_edge_is_not_enlarged_and_bytes_that_are_not_a_picture_are_refused()
    {
        var processor = CreateProcessor();

        var small = processor.ReadPreview(ImageFixtures.Read("orientation-1.jpg"), 4000);
        var text = processor.ReadPreview("This is a recipe."u8, 32);

        var facts = processor.ReadFacts(ImageFixtures.Read("orientation-1.jpg")).Value!;
        await Assert.That(small.IsRefused).IsFalse();
        await Assert
            .That(Math.Max(small.Value!.Width, small.Value.Height))
            .IsLessThanOrEqualTo(Math.Max(facts.DisplayWidth, facts.DisplayHeight));
        await Assert.That(text.Refusal).IsEqualTo(ImageRefusal.NotAnImage);
    }

    [Test]
    public async Task Bytes_that_are_not_a_picture_are_refused_and_no_variant_is_made()
    {
        var processor = CreateProcessor();
        var text = "This is a recipe, not a photograph."u8.ToArray();

        var facts = processor.ReadFacts(text);
        var variant = await processor.WriteVariantsAsync(
            text,
            [new ImageVariantRequest(ImageVariantFormat.Avif, 640, 70)]
        );
        var empty = processor.ReadFacts([]);

        await Assert.That(facts.Refusal).IsEqualTo(ImageRefusal.NotAnImage);
        await Assert.That(variant.Refusal).IsEqualTo(ImageRefusal.NotAnImage);
        await Assert.That(empty.Refusal).IsEqualTo(ImageRefusal.NotAnImage);
        await Assert.That(variant.Value).IsNull();
    }

    [Test]
    [Arguments("photo-12mp.jpg")]
    [Arguments("heic-12mp.heic")]
    public async Task A_truncated_photo_is_refused_as_damaged_and_no_variant_is_made(string fixture)
    {
        var whole = ImageFixtures.Read(fixture);

        var outcome = await CreateProcessor()
            .WriteVariantsAsync(
                whole.AsMemory(0, whole.Length * 6 / 10),
                [new ImageVariantRequest(ImageVariantFormat.Avif, 640, 70)]
            );

        await Assert.That(outcome.Refusal).IsEqualTo(ImageRefusal.Damaged);
        await Assert.That(outcome.Value).IsNull();
    }

    [Test]
    public async Task A_picture_in_a_format_we_do_not_handle_is_refused_as_unsupported()
    {
        var outcome = CreateProcessor().ReadFacts(HostileImages.CreateTinyBitmap());

        await Assert.That(outcome.Refusal).IsEqualTo(ImageRefusal.Unsupported);
    }

    [Test]
    [NotInParallel("image-memory")]
    public async Task A_picture_over_the_limit_is_refused_quickly_without_allocating_its_pixels()
    {
        var processor = CreateProcessor();
        var request = new ImageVariantRequest(ImageVariantFormat.Avif, 640, 70);

        foreach (var hostile in new[] { DeclaredOnly.Value, Compressible.Value })
        {
            var allocated = GC.GetAllocatedBytesForCurrentThread();
            var clock = Stopwatch.StartNew();

            var outcome = await processor.WriteVariantsAsync(hostile, [request]);
            var facts = processor.ReadFacts(hostile);

            clock.Stop();
            allocated = GC.GetAllocatedBytesForCurrentThread() - allocated;

            await Assert.That(outcome.Refusal).IsEqualTo(ImageRefusal.TooLarge);
            await Assert.That(facts.Refusal).IsEqualTo(ImageRefusal.TooLarge);
            await Assert.That(outcome.Value).IsNull();
            await Assert.That(clock.ElapsedMilliseconds).IsLessThan(2_000);
            await Assert
                .That(allocated)
                .IsLessThan(32L * 1024 * 1024)
                .Because($"{hostile.Length} bytes of input must not cost its pixels in memory");
        }
    }
}
