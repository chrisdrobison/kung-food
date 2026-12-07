using KungFood.Domain.Images;
using KungFood.Testing;

namespace KungFood.Imaging.Tests;

public class ImageLimits
{
    private static readonly ImageVariantRequest Request = new(ImageVariantFormat.WebP, 320, 60);

    [Test]
    public async Task A_file_over_the_byte_limit_is_refused_before_it_is_parsed()
    {
        var processor = ImagingHost.Processor(("MaxInputBytes", "1000000"));

        var outcome = await processor.ReadFactsAsync(ImageFixtures.Open("photo-12mp.jpg"));

        await Assert.That(outcome.Refusal).IsEqualTo(ImageRefusal.TooLarge);
    }

    [Test]
    public async Task A_source_with_no_end_is_cut_off_at_the_byte_limit()
    {
        var processor = ImagingHost.Processor(("MaxInputBytes", "1000000"));
        var endless = new EndlessStream();
        using var destination = new MemoryStream();

        var outcome = await processor.WriteVariantAsync(endless, destination, Request);

        await Assert.That(outcome.Refusal).IsEqualTo(ImageRefusal.TooLarge);
        await Assert.That(endless.BytesServed).IsLessThan(1_000_000 + 2 * 81_920);
        await Assert.That(destination.Length).IsEqualTo(0);
    }

    [Test]
    public async Task A_picture_over_the_pixel_limit_is_refused_and_one_under_it_is_not()
    {
        var processor = ImagingHost.Processor(("MaxPixels", "1000000"));

        var tooMany = await processor.ReadFactsAsync(ImageFixtures.Open("photo-12mp.jpg"));
        var fits = await processor.ReadFactsAsync(ImageFixtures.Open("orientation-1.jpg"));

        await Assert.That(tooMany.Refusal).IsEqualTo(ImageRefusal.TooLarge);
        await Assert.That(fits.IsRefused).IsFalse();
    }

    [Test]
    public async Task A_picture_with_a_side_over_the_edge_limit_is_refused_even_when_its_pixels_fit()
    {
        var processor = ImagingHost.Processor(("MaxEdge", "1000"));

        var tooLong = await processor.ReadFactsAsync(ImageFixtures.Open("heic-landscape.heic"));
        var fits = await processor.ReadFactsAsync(ImageFixtures.Open("orientation-1.jpg"));

        await Assert.That(tooLong.Refusal).IsEqualTo(ImageRefusal.TooLarge);
        await Assert.That(fits.IsRefused).IsFalse();
    }

    [Test]
    public async Task A_cancelled_call_stops_instead_of_returning_a_refusal()
    {
        var processor = ImagingHost.Processor();
        using var cancelled = new CancellationTokenSource();
        await cancelled.CancelAsync();

        await Assert
            .That(async () =>
                await processor.WriteVariantAsync(
                    ImageFixtures.Open("photo-12mp.jpg"),
                    new MemoryStream(),
                    Request,
                    cancelled.Token
                )
            )
            .Throws<OperationCanceledException>();
    }
}
