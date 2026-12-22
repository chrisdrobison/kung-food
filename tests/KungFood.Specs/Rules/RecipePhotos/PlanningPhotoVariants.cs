using KungFood.Domain.Images;
using KungFood.Domain.RecipePhotos;

namespace KungFood.Specs.Rules.RecipePhotos;

public class PlanningPhotoVariants
{
    [Test]
    [Arguments(4000, new[] { 320, 640, 1280, 1920 })]
    [Arguments(1920, new[] { 320, 640, 1280, 1920 })]
    [Arguments(1921, new[] { 320, 640, 1280, 1920 })]
    [Arguments(1280, new[] { 320, 640, 1280 })]
    [Arguments(1000, new[] { 320, 640, 1280 })]
    [Arguments(641, new[] { 320, 640, 1280 })]
    [Arguments(640, new[] { 320, 640 })]
    [Arguments(321, new[] { 320, 640 })]
    [Arguments(320, new[] { 320 })]
    [Arguments(50, new[] { 320 })]
    public async Task A_picture_gets_the_widths_it_is_larger_than_and_the_smallest_that_covers_it(
        int longest,
        int[] expected
    )
    {
        await Assert.That(RecipePhotoRules.ChooseEdges(longest)).IsEquivalentTo(expected);
    }

    [Test]
    public async Task A_solid_red_makes_a_hash_whose_average_colour_is_red()
    {
        var red = new ImagePreview(
            8,
            8,
            [.. Enumerable.Range(0, 64).SelectMany(_ => new byte[] { 255, 0, 0 })]
        );

        var hash = Blurhash.EncodeAutoComponents(red);

        await Assert.That(hash.Length).IsEqualTo(4 + 2 * 4 * 3);
        await Assert.That(hash[0]).IsEqualTo('L');
        await Assert.That(hash.Substring(2, 4)).IsEqualTo("TI:j");
        await Assert.That(hash).IsEqualTo("LfTI:j|cfQ|c|csUfQsUfQfQfQfQ");
    }

    [Test]
    public async Task A_tall_picture_asks_for_more_vertical_components_than_horizontal_ones()
    {
        var picture = new ImagePreview(4, 8, new byte[4 * 8 * 3]);

        var hash = Blurhash.EncodeAutoComponents(picture);

        await Assert.That(hash.Length).IsEqualTo(4 + 2 * 3 * 4);
        await Assert.That(hash[..1]).IsEqualTo("T");
    }

    [Test]
    public async Task A_hash_is_made_of_the_blurhash_characters_only()
    {
        var gradient = new ImagePreview(
            16,
            9,
            [
                .. Enumerable
                    .Range(0, 16 * 9)
                    .SelectMany(i => new[] { (byte)(i * 2), (byte)(255 - i), (byte)(i % 16 * 16) }),
            ]
        );

        var hash = Blurhash.EncodeAutoComponents(gradient);

        await Assert.That(hash).IsEqualTo("L?GdZ9b*bJo_HQbpfkbZGUj@jtbG");
        await Assert
            .That(
                hash.All(c => char.IsAsciiLetterOrDigit(c) || "#$%*+,-.:;=?@[]^_{|}~".Contains(c))
            )
            .IsTrue();
    }

    [Test]
    [Arguments("640.avif", true, 640, PhotoVariantFormat.Avif)]
    [Arguments("1920.webp", true, 1920, PhotoVariantFormat.WebP)]
    [Arguments("100.webp", false, 0, PhotoVariantFormat.Avif)]
    [Arguments("640.png", false, 0, PhotoVariantFormat.Avif)]
    [Arguments("original", false, 0, PhotoVariantFormat.Avif)]
    [Arguments("0640.avif", false, 0, PhotoVariantFormat.Avif)]
    [Arguments("-640.avif", false, 0, PhotoVariantFormat.Avif)]
    public async Task Only_the_fixed_tokens_name_a_variant(
        string token,
        bool valid,
        int edge,
        PhotoVariantFormat format
    )
    {
        await Assert.That(PhotoVariantName.TryParse(token, out var e, out var f)).IsEqualTo(valid);
        if (valid)
        {
            await Assert.That(e).IsEqualTo(edge);
            await Assert.That(f).IsEqualTo(format);
        }
    }
}
