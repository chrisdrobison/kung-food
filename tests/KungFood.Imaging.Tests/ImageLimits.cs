using KungFood.Domain.Images;
using KungFood.Testing;

namespace KungFood.Imaging.Tests;

public class ImageLimits
{
    private static readonly ImageVariantRequest Request = new(ImageVariantFormat.WebP, 320, 60);

    [Test]
    public async Task A_file_over_the_byte_limit_is_refused_before_it_is_parsed()
    {
        var processor = ImagingHost.CreateProcessor(("MaxInputBytes", "1000000"));

        var photo = ImageFixtures.Read("photo-12mp.jpg");

        var facts = processor.ReadFacts(photo);
        var variants = await processor.WriteVariantsAsync(photo, [Request]);

        await Assert.That(facts.Refusal).IsEqualTo(ImageRefusal.TooLarge);
        await Assert.That(variants.Refusal).IsEqualTo(ImageRefusal.TooLarge);
    }

    [Test]
    public async Task A_picture_over_the_pixel_limit_is_refused_and_one_under_it_is_not()
    {
        var processor = ImagingHost.CreateProcessor(("MaxPixels", "1000000"));

        var tooMany = processor.ReadFacts(ImageFixtures.Read("photo-12mp.jpg"));
        var fits = processor.ReadFacts(ImageFixtures.Read("orientation-1.jpg"));

        await Assert.That(tooMany.Refusal).IsEqualTo(ImageRefusal.TooLarge);
        await Assert.That(fits.IsRefused).IsFalse();
    }

    [Test]
    public async Task A_picture_with_a_side_over_the_edge_limit_is_refused_even_when_its_pixels_fit()
    {
        var processor = ImagingHost.CreateProcessor(("MaxEdge", "1000"));

        var tooLong = processor.ReadFacts(ImageFixtures.Read("heic-landscape.heic"));
        var fits = processor.ReadFacts(ImageFixtures.Read("orientation-1.jpg"));

        await Assert.That(tooLong.Refusal).IsEqualTo(ImageRefusal.TooLarge);
        await Assert.That(fits.IsRefused).IsFalse();
    }

    [Test]
    public async Task A_cancelled_call_stops_instead_of_returning_a_refusal()
    {
        var processor = ImagingHost.CreateProcessor();
        using var cancelled = new CancellationTokenSource();
        await cancelled.CancelAsync();

        await Assert
            .That(async () =>
                await processor.WriteVariantsAsync(
                    ImageFixtures.Read("photo-12mp.jpg"),
                    [Request],
                    cancelled.Token
                )
            )
            .Throws<OperationCanceledException>();
    }
}
