using FluentResults;
using KungFood.Application.RecipePhotos;
using KungFood.Application.Recipes;
using KungFood.Domain.Images;
using KungFood.Domain.RecipePhotos;
using KungFood.Domain.Recipes;
using KungFood.Repositories;
using KungFood.Testing;
using Microsoft.Extensions.DependencyInjection;
using Wolverine;

namespace KungFood.Specs.RecipePhotos;

public class AddingARecipePhoto
{
    [Test]
    public async Task A_photo_is_kept_as_processing_at_its_upright_size_then_becomes_ready()
    {
        await using var photos = await PhotosSystem.StartAsync(
            facts: new ImageFacts(ImageFormat.Heic, 3000, 4000, ImageOrientation.RightTop)
        );

        var added = await photos.AddAsync();

        await Assert.That(added.IsSuccess).IsTrue();
        await Assert.That(added.Value.State).IsEqualTo(RecipePhotoState.Processing);
        await Assert.That(added.Value.Width).IsEqualTo(4000);
        await Assert.That(added.Value.Height).IsEqualTo(3000);
        await Assert.That(added.Value.Format).IsEqualTo(ImageFormat.Heic);
        await Assert.That(added.Value.AddedBy).IsEqualTo(photos.Sam.AccountId);
        var ready = await photos.SettledAsync();
        await Assert.That(ready.State).IsEqualTo(RecipePhotoState.Ready);
        await Assert.That(ready.Id).IsEqualTo(added.Value.Id);
        await Assert.That(ready.Placeholder).IsNotNull();
        await Assert.That(ready.Placeholder!.Length).IsGreaterThan(10);
    }

    [Test]
    public async Task A_large_picture_gets_every_width_in_avif_and_webp_at_the_chosen_qualities()
    {
        await using var photos = await PhotosSystem.StartAsync();

        await photos.AddAsync();
        var ready = await photos.SettledAsync();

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
            .That(photos.Images.Requests.Select(r => (r.Format, r.MaxEdge, r.Quality)))
            .IsEquivalentTo(
                RecipePhotoRules.Edges.SelectMany(e =>
                    new[]
                    {
                        (ImageVariantFormat.Avif, e, RecipePhotoRules.AvifQuality),
                        (ImageVariantFormat.WebP, e, RecipePhotoRules.WebPQuality),
                    }
                )
            );
        var tall = ready.Variants.Single(v => v.Name == "640.avif");
        await Assert.That((tall.Width, tall.Height)).IsEqualTo((640, 480));
        await Assert.That(photos.Blobs.Count).IsEqualTo(1 + 8);
    }

    [Test]
    public async Task A_picture_smaller_than_a_width_is_never_enlarged_to_it()
    {
        await using var photos = await PhotosSystem.StartAsync(
            facts: new ImageFacts(ImageFormat.Jpeg, 900, 600, ImageOrientation.TopLeft)
        );

        await photos.AddAsync();
        var ready = await photos.SettledAsync();

        await Assert
            .That(ready.Variants.Select(v => v.Edge).Distinct())
            .IsEquivalentTo([320, 640, 1280]);
        var covering = ready.Variants.Single(v => v.Name == "1280.avif");
        await Assert.That((covering.Width, covering.Height)).IsEqualTo((900, 600));
    }

    [Test]
    public async Task A_picture_smaller_than_the_smallest_width_gets_that_one_at_its_own_size()
    {
        await using var photos = await PhotosSystem.StartAsync(
            facts: new ImageFacts(ImageFormat.Png, 200, 100, ImageOrientation.TopLeft)
        );

        await photos.AddAsync();
        var ready = await photos.SettledAsync();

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
        await using var photos = await PhotosSystem.StartAsync();
        var first = await photos.AddAsync();
        await photos.SettledAsync();
        photos.Images.Facts = new ImageFacts(ImageFormat.Png, 200, 100, ImageOrientation.TopLeft);

        var second = await photos.AddAsync(content: [9, 9, 9]);
        var ready = await photos.SettledAsync();

        await Assert.That(second.Value.Id).IsNotEqualTo(first.Value.Id);
        await Assert.That(ready.Id).IsEqualTo(second.Value.Id);
        await Assert.That(ready.Format).IsEqualTo(ImageFormat.Png);
        await WaitForBlobs(photos, 1 + 2);
        var versions = await photos.System.Send<Result<IReadOnlyList<RecipeVersionListing>>>(
            new ListRecipeVersions(photos.Sam.Caller, photos.Recipe.Id)
        );
        await Assert.That(versions.Value.Select(v => v.Version)).IsEquivalentTo([1]);
        await Assert.That((await photos.ReadAsync()).Version).IsEqualTo(1);
    }

    [Test]
    public async Task Removing_the_photo_removes_the_original_and_every_variant_and_removing_again_is_not_found()
    {
        await using var photos = await PhotosSystem.StartAsync();
        await photos.AddAsync();
        await photos.SettledAsync();
        await Assert.That(photos.Blobs.Count).IsEqualTo(9);

        var removed = await photos.RemoveAsync();

        await Assert.That(removed.IsSuccess).IsTrue();
        await WaitForBlobs(photos, 0);
        await Assert.That((await photos.ReadAsync()).Photo).IsNull();
        var again = await photos.RemoveAsync();
        await Assert.That(again.HasError<NoSuchRecipePhoto>()).IsTrue();
    }

    [Test]
    public async Task Removing_the_photo_of_a_recipe_that_has_none_is_not_found()
    {
        await using var photos = await PhotosSystem.StartAsync();

        var removed = await photos.RemoveAsync();

        await Assert.That(removed.HasError<NoSuchRecipePhoto>()).IsTrue();
    }

    [Test]
    public async Task A_file_that_is_not_a_picture_is_refused_before_anything_is_stored()
    {
        await using var photos = await PhotosSystem.StartAsync();
        photos.Images.Facts = null;

        var added = await photos.AddAsync();

        await Assert.That(ReasonOf(added)).IsEqualTo(RecipePhotoReason.NotAnImage);
        await Assert.That(photos.Blobs.Count).IsEqualTo(0);
        await Assert.That((await photos.ReadAsync()).Photo).IsNull();
    }

    [Test]
    public async Task An_empty_file_is_refused_and_so_is_a_format_the_page_does_not_accept()
    {
        await using var photos = await PhotosSystem.StartAsync();

        var empty = await photos.AddAsync(content: []);
        photos.Images.Facts = new ImageFacts(ImageFormat.Gif, 100, 100, ImageOrientation.TopLeft);
        var gif = await photos.AddAsync();
        photos.Images.Facts = new ImageFacts(ImageFormat.Avif, 100, 100, ImageOrientation.TopLeft);
        var avif = await photos.AddAsync();

        await Assert.That(ReasonOf(empty)).IsEqualTo(RecipePhotoReason.Empty);
        await Assert.That(ReasonOf(gif)).IsEqualTo(RecipePhotoReason.Unsupported);
        await Assert.That(ReasonOf(avif)).IsEqualTo(RecipePhotoReason.Unsupported);
        await Assert.That(photos.Blobs.Count).IsEqualTo(0);
    }

    [Test]
    public async Task A_decoder_refusal_is_a_refusal_and_stores_nothing()
    {
        await using var photos = await PhotosSystem.StartAsync();

        photos.Images.FactsRefusal = ImageRefusal.Unsupported;
        var unsupported = await photos.AddAsync();
        photos.Images.FactsRefusal = ImageRefusal.Damaged;
        var damaged = await photos.AddAsync();
        photos.Images.FactsRefusal = ImageRefusal.TooLarge;
        var tooLarge = await photos.AddAsync();

        await Assert.That(ReasonOf(unsupported)).IsEqualTo(RecipePhotoReason.Unsupported);
        await Assert.That(ReasonOf(damaged)).IsEqualTo(RecipePhotoReason.NotAnImage);
        await Assert.That(tooLarge.HasError<RecipePhotoTooLarge>()).IsTrue();
        await Assert.That(photos.Blobs.Count).IsEqualTo(0);
    }

    [Test]
    public async Task A_file_over_the_limit_is_refused_without_being_read_and_the_old_photo_stays()
    {
        await using var photos = await PhotosSystem.StartAsync();
        await photos.AddAsync();
        var before = await photos.SettledAsync();
        var blobs = photos.Blobs.Count;

        var added = await photos.AddAsync(content: new byte[RecipePhotoRules.MaxBytes + 1]);

        await Assert.That(added.HasError<RecipePhotoTooLarge>()).IsTrue();
        await Assert.That(photos.Blobs.Count).IsEqualTo(blobs);
        await Assert.That((await photos.ReadAsync()).Photo!.Id).IsEqualTo(before.Id);
    }

    [Test]
    public async Task A_picture_the_decoder_refuses_later_makes_the_photo_failed_with_no_variants_kept()
    {
        await using var photos = await PhotosSystem.StartAsync();
        photos.Images.RefusesEverything = true;

        await photos.AddAsync();
        var failed = await photos.SettledAsync();

        await Assert.That(failed.State).IsEqualTo(RecipePhotoState.Failed);
        await Assert.That(failed.Failure).IsEqualTo(RecipePhotoFailure.Damaged);
        await Assert.That(failed.Variants).IsEmpty();
        await Assert.That(photos.Blobs.Count).IsEqualTo(1);
    }

    [Test]
    public async Task A_picture_whose_preview_is_refused_makes_the_photo_failed_with_the_reason()
    {
        await using var photos = await PhotosSystem.StartAsync();
        photos.Images.PreviewRefusal = ImageRefusal.TooLarge;

        await photos.AddAsync();
        var failed = await photos.SettledAsync();

        await Assert.That(failed.State).IsEqualTo(RecipePhotoState.Failed);
        await Assert.That(failed.Failure).IsEqualTo(RecipePhotoFailure.TooLarge);
    }

    [Test]
    public async Task Running_the_background_step_again_after_it_finished_changes_nothing()
    {
        await using var photos = await PhotosSystem.StartAsync();
        await photos.AddAsync();
        var ready = await photos.SettledAsync();
        var blobs = photos.Blobs.Count;
        var requests = photos.Images.Requests.Count;

        await photos.System.Send(
            new MakePhotoVariants(photos.Sam.Caller, photos.Recipe.Id, ready.Id)
        );

        await Assert.That(photos.Blobs.Count).IsEqualTo(blobs);
        await Assert.That(photos.Images.Requests.Count).IsEqualTo(requests);
        await Assert
            .That((await photos.ReadAsync()).Photo!.Variants.Select(v => v.Blob))
            .IsEquivalentTo(ready.Variants.Select(v => v.Blob));
    }

    [Test]
    public async Task The_background_step_of_a_replaced_photo_does_nothing()
    {
        await using var photos = await PhotosSystem.StartAsync();
        await photos.AddAsync();
        await photos.SettledAsync();
        var current = (await photos.AddAsync()).Value;
        await photos.SettledAsync();
        var requests = photos.Images.Requests.Count;

        await photos.System.Send(
            new MakePhotoVariants(photos.Sam.Caller, photos.Recipe.Id, Guid.NewGuid())
        );

        await Assert.That(photos.Images.Requests.Count).IsEqualTo(requests);
        await Assert.That((await photos.ReadAsync()).Photo!.Id).IsEqualTo(current.Id);
    }

    [Test]
    public async Task A_blob_store_that_fails_midway_leaves_a_failed_photo_and_no_variant_blobs()
    {
        await using var photos = await PhotosSystem.StartAsync(services =>
            services.AddSingleton<IBlobStore>(sp => new FailingBlobStore(
                sp.GetRequiredService<InMemoryBlobStore>(),
                storesBeforeFailing: 4
            ))
        );

        await photos.AddAsync();
        var failed = await photos.SettledAsync();

        await Assert.That(failed.State).IsEqualTo(RecipePhotoState.Failed);
        await Assert.That(failed.Failure).IsEqualTo(RecipePhotoFailure.Unavailable);
        await Assert.That(photos.Blobs.Count).IsEqualTo(1);
    }

    [Test]
    public async Task A_blob_store_that_will_not_remove_leaves_the_removal_queued_and_does_not_fail_the_replace()
    {
        await using var photos = await PhotosSystem.StartAsync(services =>
            services.AddSingleton<IBlobStore>(sp => new FailingBlobStore(
                sp.GetRequiredService<InMemoryBlobStore>(),
                storesBeforeFailing: int.MaxValue
            ))
        );
        await photos.AddAsync();
        await photos.SettledAsync();
        var store = (FailingBlobStore)photos.System.Fake<IBlobStore>();
        store.RefusesRemoval = true;

        var replaced = await photos.AddAsync();
        var ready = await photos.SettledAsync();

        await Assert.That(replaced.IsSuccess).IsTrue();
        await Assert.That(ready.State).IsEqualTo(RecipePhotoState.Ready);
        await Assert.That(ready.Id).IsEqualTo(replaced.Value.Id);
        await Assert.That(photos.Blobs.Count).IsGreaterThan(9);
    }

    [Test]
    public async Task A_photo_whose_sizes_are_not_made_in_the_time_allowed_fails_and_keeps_no_variants()
    {
        var clock = new FakeClock();
        await using var photos = await PhotosSystem.StartAsync(services =>
            services.AddSingleton<TimeProvider>(clock)
        );
        photos.Images.VariantTakes = Timeout.InfiniteTimeSpan;

        await photos.AddAsync();
        await WaitForRequests(photos, 1);
        clock.Advance(RecipePhotoRules.VariantsBudget);
        var failed = await photos.SettledAsync();

        await Assert.That(failed.State).IsEqualTo(RecipePhotoState.Failed);
        await Assert.That(failed.Failure).IsEqualTo(RecipePhotoFailure.Unavailable);
        await Assert.That(photos.Blobs.Count).IsEqualTo(1);
    }

    [Test]
    public async Task Making_the_sizes_is_allowed_longer_than_other_background_work()
    {
        await using var photos = await PhotosSystem.StartAsync(services =>
            services.ConfigureWolverine(options =>
                options.DefaultExecutionTimeout = TimeSpan.FromMilliseconds(500)
            )
        );
        photos.Images.VariantTakes = TimeSpan.FromMilliseconds(250);

        await photos.AddAsync();
        var ready = await photos.SettledAsync();

        await Assert.That(ready.State).IsEqualTo(RecipePhotoState.Ready);
        await Assert.That(ready.Variants.Count).IsEqualTo(8);
    }

    private static async Task WaitForRequests(PhotosSystem photos, int expected)
    {
        var deadline = DateTime.UtcNow.AddSeconds(15);
        while (photos.Images.Requests.Count < expected && DateTime.UtcNow < deadline)
            await Task.Delay(20);
    }

    private static RecipePhotoReason? ReasonOf(Result<RecipePhoto> result) =>
        result.Errors.OfType<RecipePhotoInvalid>().SingleOrDefault()?.Reason;

    internal static async Task WaitForBlobs(PhotosSystem photos, int expected)
    {
        var deadline = DateTime.UtcNow.AddSeconds(15);
        while (photos.Blobs.Count != expected && DateTime.UtcNow < deadline)
            await Task.Delay(20);
        await Assert.That(photos.Blobs.Count).IsEqualTo(expected);
    }
}
