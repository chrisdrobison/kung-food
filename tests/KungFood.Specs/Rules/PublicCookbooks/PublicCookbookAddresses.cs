using KungFood.Domain.Blobs;
using KungFood.Domain.Images;
using KungFood.Domain.PublicCookbooks;
using KungFood.Domain.RecipePhotos;

namespace KungFood.Specs.Rules.PublicCookbooks;

public class PublicCookbookAddresses
{
    private static PhotoVariant CreateVariant(int edge, PhotoVariantFormat format) =>
        new(edge, edge, edge * 3 / 4, format, new BlobId(Guid.NewGuid()), 1);

    private static RecipePhoto CreatePhoto(params PhotoVariant[] variants) =>
        new(
            Guid.NewGuid(),
            Guid.NewGuid(),
            new BlobId(Guid.NewGuid()),
            ImageFormat.Jpeg,
            4000,
            3000,
            RecipePhotoState.Ready,
            Guid.NewGuid(),
            DateTimeOffset.UnixEpoch,
            Variants: variants
        );

    [Test]
    public async Task A_made_token_is_one_of_ours_and_text_of_another_shape_is_not()
    {
        await Assert
            .That(PublicCookbookRules.IsToken(PublicCookbookRules.GenerateToken()))
            .IsTrue();
        await Assert.That(PublicCookbookRules.IsToken(null)).IsFalse();
        await Assert.That(PublicCookbookRules.IsToken("")).IsFalse();
        await Assert.That(PublicCookbookRules.IsToken(new string('a', 42))).IsFalse();
        await Assert.That(PublicCookbookRules.IsToken(new string('a', 44))).IsFalse();
        await Assert.That(PublicCookbookRules.IsToken(new string('a', 42) + "+")).IsFalse();
        await Assert.That(PublicCookbookRules.IsToken(new string('a', 42) + "/")).IsFalse();
    }

    [Test]
    public async Task The_paths_are_under_c_and_a_photo_names_its_variant_and_its_version()
    {
        var token = PublicCookbookRules.GenerateToken();
        var recipe = Guid.NewGuid();
        var photo = CreatePhoto(CreateVariant(640, PhotoVariantFormat.WebP));

        await Assert.That(PublicCookbookRules.BuildCookbookPath(token)).IsEqualTo($"/c/{token}");
        await Assert
            .That(PublicCookbookRules.BuildRecipePath(token, recipe))
            .IsEqualTo($"/c/{token}/{recipe}");
        await Assert
            .That(PublicCookbookRules.BuildPhotoPath(token, recipe, photo, photo.Variants[0]))
            .IsEqualTo($"/c/{token}/{recipe}/photo/640.webp?v={photo.Id:N}");
    }

    [Test]
    public async Task The_preview_is_the_largest_webp_of_at_most_1280_or_the_smallest_there_is()
    {
        var several = CreatePhoto(
            CreateVariant(320, PhotoVariantFormat.WebP),
            CreateVariant(1280, PhotoVariantFormat.Avif),
            CreateVariant(960, PhotoVariantFormat.WebP),
            CreateVariant(1280, PhotoVariantFormat.WebP),
            CreateVariant(1920, PhotoVariantFormat.WebP)
        );
        var onlyLarge = CreatePhoto(
            CreateVariant(2400, PhotoVariantFormat.WebP),
            CreateVariant(1920, PhotoVariantFormat.WebP)
        );

        await Assert.That(PublicCookbookRules.FindPreviewVariant(several)!.Edge).IsEqualTo(1280);
        await Assert
            .That(PublicCookbookRules.FindPreviewVariant(several)!.Format)
            .IsEqualTo(PhotoVariantFormat.WebP);
        await Assert.That(PublicCookbookRules.FindPreviewVariant(onlyLarge)!.Edge).IsEqualTo(1920);
        await Assert
            .That(
                PublicCookbookRules.FindPreviewVariant(
                    CreatePhoto(CreateVariant(320, PhotoVariantFormat.Avif))
                )
            )
            .IsNull();
        await Assert.That(PublicCookbookRules.FindPreviewVariant(null)).IsNull();
    }
}
