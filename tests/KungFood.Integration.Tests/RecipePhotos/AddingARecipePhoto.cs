using FluentResults;
using KungFood.Application.RecipePhotos;
using KungFood.Application.Recipes;
using KungFood.Domain.Households;
using KungFood.Domain.Images;
using KungFood.Domain.RecipePhotos;
using KungFood.Domain.Recipes;
using KungFood.Integration.Tests.UseCases;
using KungFood.Testing;

namespace KungFood.Integration.Tests.RecipePhotos;

public class AddingARecipePhoto
{
    [ClassDataSource<UseCaseSystem>(Shared = SharedType.PerTestSession)]
    public required UseCaseSystem App { get; init; }

    /// <summary>A picture longer than 1920, so it gets every width.</summary>
    private static byte[] CreateLargePicture() => GeneratedPictures.CreatePng(1921, 1081);

    private static RecipePhotoReason? GetReason(Result<RecipePhoto> result) =>
        result.Errors.OfType<RecipePhotoInvalid>().SingleOrDefault()?.Reason;

    [Test]
    public async Task A_photo_is_kept_as_processing_at_its_upright_size_then_becomes_ready()
    {
        var photos = await PhotoWorld.StartAsync(App);

        var added = await photos.AddAsync(ImageFixtures.Read("heic-portrait-rotated.heic"));

        await Assert.That(added.IsSuccess).IsTrue();
        await Assert.That(added.Value.State).IsEqualTo(RecipePhotoState.Processing);
        await Assert.That(added.Value.Width).IsEqualTo(1536);
        await Assert.That(added.Value.Height).IsEqualTo(2040);
        await Assert.That(added.Value.Format).IsEqualTo(ImageFormat.Heic);
        await Assert.That(added.Value.AddedBy).IsEqualTo(photos.Sam.AccountId);
        var ready = await photos.WaitUntilSettledAsync();
        await Assert.That(ready.State).IsEqualTo(RecipePhotoState.Ready);
        await Assert.That(ready.Id).IsEqualTo(added.Value.Id);
        await Assert.That(ready.Placeholder).IsNotNull();
        await Assert.That(ready.Placeholder!.Length).IsGreaterThan(10);
    }

    [Test]
    public async Task A_large_picture_gets_every_width_in_avif_and_webp_at_the_chosen_qualities()
    {
        var photos = await PhotoWorld.StartAsync(App);
        var picture = CreateLargePicture();

        await photos.AddAsync(picture);
        var ready = await photos.WaitUntilSettledAsync();

        await Assert
            .That(ready.Variants.Select(v => v.Name))
            .IsEquivalentTo([
                "320.avif",
                "320.webp",
                "640.avif",
                "640.webp",
                "1280.avif",
                "1280.webp",
                "1920.avif",
                "1920.webp",
            ]);
        await Assert
            .That(
                App.Images.GetScript(picture).Requests.Select(r => (r.Format, r.MaxEdge, r.Quality))
            )
            .IsEquivalentTo(
                RecipePhotoRules.Edges.SelectMany(e =>
                    new[]
                    {
                        (ImageVariantFormat.Avif, e, RecipePhotoRules.AvifQuality),
                        (ImageVariantFormat.WebP, e, RecipePhotoRules.WebPQuality),
                    }
                )
            );
        var wide = ready.Variants.Single(v => v.Name == "640.avif");
        await Assert.That((wide.Width, wide.Height)).IsEqualTo((640, 360));
        await Assert.That(photos.Blobs).IsEqualTo(1 + 8);
    }

    [Test]
    public async Task A_picture_smaller_than_a_width_is_never_enlarged_to_it()
    {
        var photos = await PhotoWorld.StartAsync(App);

        await photos.AddAsync(GeneratedPictures.CreatePng(900, 600));
        var ready = await photos.WaitUntilSettledAsync();

        await Assert
            .That(ready.Variants.Select(v => v.Edge).Distinct())
            .IsEquivalentTo([320, 640, 1280]);
        var covering = ready.Variants.Single(v => v.Name == "1280.avif");
        await Assert.That((covering.Width, covering.Height)).IsEqualTo((900, 600));
    }

    [Test]
    public async Task A_picture_smaller_than_the_smallest_width_gets_that_one_at_its_own_size()
    {
        var photos = await PhotoWorld.StartAsync(App);

        await photos.AddAsync(GeneratedPictures.CreatePng(200, 100));
        var ready = await photos.WaitUntilSettledAsync();

        await Assert
            .That(ready.Variants.Select(v => v.Name))
            .IsEquivalentTo(["320.avif", "320.webp"]);
        await Assert
            .That(ready.Variants.Select(v => (v.Width, v.Height)).Distinct())
            .IsEquivalentTo([(200, 100)]);
    }

    [Test]
    public async Task Replacing_the_photo_removes_the_old_original_and_variants_and_makes_no_recipe_version()
    {
        var photos = await PhotoWorld.StartAsync(App);
        var first = await photos.AddAsync(CreateLargePicture());
        await photos.WaitUntilSettledAsync();

        var second = await photos.AddAsync(GeneratedPictures.CreatePng(200, 100));
        var ready = await photos.WaitUntilSettledAsync();

        await Assert.That(second.Value.Id).IsNotEqualTo(first.Value.Id);
        await Assert.That(ready.Id).IsEqualTo(second.Value.Id);
        await Assert.That(ready.Format).IsEqualTo(ImageFormat.Png);
        await Assert.That(await photos.WaitForBlobCountAsync(1 + 2)).IsTrue();
        var versions = await App.Send<Result<IReadOnlyList<RecipeVersionListing>>>(
            new ListRecipeVersions(photos.Sam, photos.Recipe.Id)
        );
        await Assert.That(versions.Value.Select(v => v.Version)).IsEquivalentTo([1]);
        await Assert.That((await photos.ReadAsync()).Version).IsEqualTo(1);
    }

    [Test]
    public async Task Removing_the_photo_removes_the_original_and_every_variant_and_removing_again_is_not_found()
    {
        var photos = await PhotoWorld.StartAsync(App);
        await photos.AddAsync(CreateLargePicture());
        await photos.WaitUntilSettledAsync();
        await Assert.That(photos.Blobs).IsEqualTo(9);

        var removed = await photos.RemoveAsync();

        await Assert.That(removed.IsSuccess).IsTrue();
        await Assert.That(await photos.WaitForBlobCountAsync(0)).IsTrue();
        await Assert.That((await photos.ReadAsync()).Photo).IsNull();
        var again = await photos.RemoveAsync();
        await Assert.That(again.HasError<NoSuchRecipePhoto>()).IsTrue();
    }

    [Test]
    public async Task Removing_the_photo_of_a_recipe_that_has_none_is_not_found()
    {
        var photos = await PhotoWorld.StartAsync(App);

        var removed = await photos.RemoveAsync();

        await Assert.That(removed.HasError<NoSuchRecipePhoto>()).IsTrue();
    }

    [Test]
    public async Task A_file_that_is_not_a_picture_is_refused_before_anything_is_stored()
    {
        var photos = await PhotoWorld.StartAsync(App);

        var added = await photos.AddAsync("Not a photograph, a recipe."u8.ToArray());

        await Assert.That(GetReason(added)).IsEqualTo(RecipePhotoReason.NotAnImage);
        await Assert.That(photos.Blobs).IsEqualTo(0);
        await Assert.That((await photos.ReadAsync()).Photo).IsNull();
    }

    [Test]
    public async Task An_empty_file_is_refused_and_so_is_a_format_the_page_does_not_accept()
    {
        var photos = await PhotoWorld.StartAsync(App);
        byte[] gif =
        [
            0x47,
            0x49,
            0x46,
            0x38,
            0x39,
            0x61,
            0x01,
            0x00,
            0x01,
            0x00,
            0x80,
            0x00,
            0x00,
            0x00,
            0x00,
            0x00,
            0xFF,
            0xFF,
            0xFF,
            0x21,
            0xF9,
            0x04,
            0x01,
            0x00,
            0x00,
            0x00,
            0x00,
            0x2C,
            0x00,
            0x00,
            0x00,
            0x00,
            0x01,
            0x00,
            0x01,
            0x00,
            0x00,
            0x02,
            0x02,
            0x44,
            0x01,
            0x00,
            0x3B,
        ];
        var avif = await EncodeAvifAsync(GeneratedPictures.CreatePng(100, 100));

        var emptied = await photos.AddAsync([]);
        var gifted = await photos.AddAsync(gif);
        var avifed = await photos.AddAsync(avif);

        await Assert.That(GetReason(emptied)).IsEqualTo(RecipePhotoReason.Empty);
        await Assert.That(GetReason(gifted)).IsEqualTo(RecipePhotoReason.Unsupported);
        await Assert.That(GetReason(avifed)).IsEqualTo(RecipePhotoReason.Unsupported);
        await Assert.That(photos.Blobs).IsEqualTo(0);
    }

    [Test]
    public async Task A_decoder_refusal_is_a_refusal_and_stores_nothing()
    {
        var photos = await PhotoWorld.StartAsync(App);
        var one = GeneratedPictures.CreatePng(100, 100);
        var two = GeneratedPictures.CreatePng(100, 100);
        var three = GeneratedPictures.CreatePng(100, 100);
        App.Images.GetScript(one).FactsRefusal = ImageRefusal.Unsupported;
        App.Images.GetScript(two).FactsRefusal = ImageRefusal.Damaged;
        App.Images.GetScript(three).FactsRefusal = ImageRefusal.TooLarge;

        var unsupported = await photos.AddAsync(one);
        var damaged = await photos.AddAsync(two);
        var tooLarge = await photos.AddAsync(three);

        await Assert.That(GetReason(unsupported)).IsEqualTo(RecipePhotoReason.Unsupported);
        await Assert.That(GetReason(damaged)).IsEqualTo(RecipePhotoReason.NotAnImage);
        await Assert.That(tooLarge.HasError<RecipePhotoTooLarge>()).IsTrue();
        await Assert.That(photos.Blobs).IsEqualTo(0);
    }

    [Test]
    public async Task A_file_over_the_limit_is_refused_without_being_read_and_the_old_photo_stays()
    {
        var photos = await PhotoWorld.StartAsync(App);
        await photos.AddAsync(CreateLargePicture());
        var before = await photos.WaitUntilSettledAsync();
        var blobs = photos.Blobs;

        var added = await photos.AddAsync(new byte[RecipePhotoRules.MaxBytes + 1]);

        await Assert.That(added.HasError<RecipePhotoTooLarge>()).IsTrue();
        await Assert.That(photos.Blobs).IsEqualTo(blobs);
        await Assert.That((await photos.ReadAsync()).Photo!.Id).IsEqualTo(before.Id);
    }

    [Test]
    public async Task A_picture_the_decoder_refuses_later_makes_the_photo_failed_with_no_variants_kept()
    {
        var photos = await PhotoWorld.StartAsync(App);
        var picture = GeneratedPictures.CreatePng(400, 300);
        App.Images.GetScript(picture).VariantRefusal = ImageRefusal.Damaged;

        await photos.AddAsync(picture);
        var failed = await photos.WaitUntilSettledAsync();

        await Assert.That(failed.State).IsEqualTo(RecipePhotoState.Failed);
        await Assert.That(failed.Failure).IsEqualTo(RecipePhotoFailure.Damaged);
        await Assert.That(failed.Variants).IsEmpty();
        await Assert.That(photos.Blobs).IsEqualTo(1);
    }

    [Test]
    public async Task A_picture_whose_preview_is_refused_makes_the_photo_failed_with_the_reason()
    {
        var photos = await PhotoWorld.StartAsync(App);
        var picture = GeneratedPictures.CreatePng(400, 300);
        App.Images.GetScript(picture).PreviewRefusal = ImageRefusal.TooLarge;

        await photos.AddAsync(picture);
        var failed = await photos.WaitUntilSettledAsync();

        await Assert.That(failed.State).IsEqualTo(RecipePhotoState.Failed);
        await Assert.That(failed.Failure).IsEqualTo(RecipePhotoFailure.TooLarge);
    }

    [Test]
    public async Task Running_the_background_step_again_after_it_finished_changes_nothing()
    {
        var photos = await PhotoWorld.StartAsync(App);
        var picture = CreateLargePicture();
        await photos.AddAsync(picture);
        var ready = await photos.WaitUntilSettledAsync();
        var blobs = photos.Blobs;
        var requests = App.Images.GetScript(picture).Requests.Count;

        await App.Send(new MakePhotoVariants(photos.Sam, photos.Recipe.Id, ready.Id));

        await Assert.That(photos.Blobs).IsEqualTo(blobs);
        await Assert.That(App.Images.GetScript(picture).Requests.Count).IsEqualTo(requests);
        await Assert
            .That((await photos.ReadAsync()).Photo!.Variants.Select(v => v.Blob))
            .IsEquivalentTo(ready.Variants.Select(v => v.Blob));
    }

    [Test]
    public async Task The_background_step_of_a_replaced_photo_does_nothing()
    {
        var photos = await PhotoWorld.StartAsync(App);
        await photos.AddAsync(CreateLargePicture());
        await photos.WaitUntilSettledAsync();
        var picture = CreateLargePicture();
        var current = (await photos.AddAsync(picture)).Value;
        await photos.WaitUntilSettledAsync();
        var requests = App.Images.GetScript(picture).Requests.Count;

        await App.Send(new MakePhotoVariants(photos.Sam, photos.Recipe.Id, Guid.NewGuid()));

        await Assert.That(App.Images.GetScript(picture).Requests.Count).IsEqualTo(requests);
        await Assert.That((await photos.ReadAsync()).Photo!.Id).IsEqualTo(current.Id);
    }

    [Test]
    public async Task A_blob_store_that_fails_midway_leaves_a_failed_photo_and_no_variant_blobs()
    {
        var photos = await PhotoWorld.StartAsync(App);
        App.Blobs.FailStoresAfter(photos.Sam.HouseholdId, 4);

        await photos.AddAsync(CreateLargePicture());
        var failed = await photos.WaitUntilSettledAsync();

        await Assert.That(failed.State).IsEqualTo(RecipePhotoState.Failed);
        await Assert.That(failed.Failure).IsEqualTo(RecipePhotoFailure.Unavailable);
        await Assert.That(photos.Blobs).IsEqualTo(1);
    }

    [Test]
    public async Task A_blob_store_that_will_not_remove_leaves_the_removal_queued_and_does_not_fail_the_replace()
    {
        var photos = await PhotoWorld.StartAsync(App);
        await photos.AddAsync(CreateLargePicture());
        await photos.WaitUntilSettledAsync();
        App.Blobs.RefuseRemovals(photos.Sam.HouseholdId);

        try
        {
            var replaced = await photos.AddAsync(CreateLargePicture());
            var ready = await photos.WaitUntilSettledAsync();

            await Assert.That(replaced.IsSuccess).IsTrue();
            await Assert.That(ready.State).IsEqualTo(RecipePhotoState.Ready);
            await Assert.That(ready.Id).IsEqualTo(replaced.Value.Id);
            await Assert.That(photos.Blobs).IsGreaterThan(9);
        }
        finally
        {
            App.Blobs.AllowRemovals(photos.Sam.HouseholdId);
        }
    }

    [Test]
    public async Task Making_the_sizes_is_allowed_longer_than_other_background_work()
    {
        var photos = await PhotoWorld.StartAsync(App);
        var picture = GeneratedPictures.CreatePng(200, 100);
        App.Images.GetScript(picture).VariantTakes = TimeSpan.FromSeconds(6);

        await photos.AddAsync(picture);
        var ready = await photos.WaitUntilSettledAsync();

        await Assert.That(ready.State).IsEqualTo(RecipePhotoState.Ready);
        await Assert.That(ready.Variants.Count).IsEqualTo(2);
    }

    private async Task<byte[]> EncodeAvifAsync(byte[] picture)
    {
        var outcome = await App.Images.WriteVariantsAsync(
            picture,
            [new ImageVariantRequest(ImageVariantFormat.Avif, 100, 70)]
        );
        await Assert.That(outcome.IsRefused).IsFalse();
        return outcome.Value![0].Content;
    }
}
