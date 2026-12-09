using FluentResults;
using KungFood.Application.Imports;
using KungFood.Application.Recipes;
using KungFood.Domain.Households;
using KungFood.Domain.Images;
using KungFood.Domain.Imports;
using KungFood.Domain.RecipePhotos;
using KungFood.Domain.Recipes;
using KungFood.Repositories;
using KungFood.Specs.Eaters;
using KungFood.Specs.RecipePhotos;
using KungFood.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace KungFood.Specs.Imports;

public class KeepingThePagesPhoto
{
    private static readonly Uri Picture = new("https://recipes.example/p.jpg");
    private static readonly byte[] Bytes = [9, 8, 7, 6, 5];

    private static ImageFacts Facts(
        int width = 1200,
        int height = 800,
        ImageFormat format = ImageFormat.Jpeg
    ) => new(format, width, height, ImageOrientation.TopLeft);

    private static async Task<(SpecSystem System, SignedUpAccount Sam)> StartAsync(
        ImageFacts? facts = null
    )
    {
        var system = await ImportsSystem.StartAsync();
        system.Fake<FakeImageProcessor>().Facts = facts ?? Facts();
        return (system, await SignedUpAccount.RegisterAsync(system, "sam@example.com", "Sam"));
    }

    private static async Task<Import> ImportedAsync(
        SpecSystem system,
        SignedUpAccount who,
        ExtractedRecipe? recipe = null,
        Uri? finalUrl = null,
        bool servePicture = true
    )
    {
        var page = ImportsSystem.PageOf("<html>Pancakes</html>", finalUrl);
        system.Fake<FakePageFetcher>().Serve(ImportsSystem.Page, page);
        system
            .Fake<FakeRecipePageReader>()
            .Serve(page.FinalUrl, recipe ?? ImportsSystem.Pancakes());
        if (servePicture)
            system.Fake<FakePageFetcher>().ServeImage(Picture, Bytes);
        var started = await ImportsSystem.StartedAsync(system, who.Caller, ImportsSystem.Page);
        return await ImageSettledAsync(system, who.Caller, started.Id);
    }

    // Waits for the import to be drafted and its photo to stop being fetched.
    private static async Task<Import> ImageSettledAsync(
        SpecSystem system,
        Caller caller,
        Guid importId
    )
    {
        var deadline = DateTime.UtcNow.AddSeconds(15);
        while (true)
        {
            var read = (await system.Send<Result<Import>>(new GetImport(caller, importId))).Value;
            if (
                read.Status is not (ImportStatus.Queued or ImportStatus.Fetched)
                    && read.Image?.State != ImportImageState.Fetching
                || DateTime.UtcNow > deadline
            )
                return read;
            await Task.Delay(20);
        }
    }

    private static async Task<Import> ReadAsync(
        SpecSystem system,
        SignedUpAccount who,
        Guid importId
    ) => (await system.Send<Result<Import>>(new GetImport(who.Caller, importId))).Value;

    private static CreateRecipe Reviewed(
        SignedUpAccount sam,
        Guid importId,
        bool keepPhoto = true
    ) =>
        new(
            sam.Caller,
            "Pancakes",
            [
                new IngredientGroupDraft(
                    null,
                    [new IngredientLineDraft("2 eggs", 2, 1, null, "eggs", null)]
                ),
            ],
            [new StepGroupDraft(null, [new("Whisk.")])],
            importId,
            KeepPhoto: keepPhoto
        );

    private static async Task<Recipe> RecipeAsync(
        SpecSystem system,
        SignedUpAccount who,
        Guid recipeId
    )
    {
        var deadline = DateTime.UtcNow.AddSeconds(15);
        while (true)
        {
            var recipe = (
                await system.Send<Result<Recipe>>(new GetRecipe(who.Caller, recipeId))
            ).Value;
            if (
                recipe.Photo is not { State: RecipePhotoState.Processing }
                || DateTime.UtcNow > deadline
            )
                return recipe;
            await Task.Delay(20);
        }
    }

    [Test]
    public async Task A_page_with_an_image_ends_with_a_kept_picture_and_a_small_preview_beside_the_draft()
    {
        var (system, sam) = await StartAsync();
        await using var _ = system;

        var import = await ImportedAsync(system, sam);

        await Assert.That(import.Status).IsEqualTo(ImportStatus.Drafted);
        await Assert.That(import.Draft).IsNotNull();
        var image = import.Image!;
        await Assert.That(image.State).IsEqualTo(ImportImageState.Kept);
        await Assert
            .That((image.Format, image.Width, image.Height))
            .IsEqualTo((ImageFormat.Jpeg, 1200, 800));
        var blobs = system.Fake<InMemoryBlobStore>();
        await Assert.That(blobs.Count).IsEqualTo(3);
        await Assert
            .That((await blobs.ReadAsync(sam.Caller.HouseholdId, image.Original!.Value))!.Content)
            .IsEquivalentTo(Bytes);
        var preview = (
            await system.Send<Result<KungFood.Domain.Blobs.Blob>>(
                new GetImportImage(sam.Caller, import.Id)
            )
        ).Value;
        await Assert.That(preview.ContentType).IsEqualTo("image/webp");
        var requested = system.Fake<FakeImageProcessor>().Requests.Single();
        await Assert
            .That((requested.Format, requested.MaxEdge))
            .IsEqualTo((ImageVariantFormat.WebP, 640));
    }

    [Test]
    public async Task The_draft_is_offered_before_the_picture_arrives_and_the_state_is_fetching_until_it_does()
    {
        var (system, sam) = await StartAsync();
        await using var _ = system;
        var release = system.Fake<FakePageFetcher>().HoldImages();

        var page = ImportsSystem.PageOf("<html>Pancakes</html>");
        system.Fake<FakePageFetcher>().Serve(ImportsSystem.Page, page);
        system.Fake<FakeRecipePageReader>().Serve(page.FinalUrl, ImportsSystem.Pancakes());
        system.Fake<FakePageFetcher>().ServeImage(Picture, Bytes);
        var started = await ImportsSystem.StartedAsync(system, sam.Caller, ImportsSystem.Page);
        var drafted = await ImportsSystem.SettledAsync(system, sam.Caller, started.Id);

        await Assert.That(drafted.Status).IsEqualTo(ImportStatus.Drafted);
        await Assert.That(drafted.Image!.State).IsEqualTo(ImportImageState.Fetching);
        release();
        var kept = await ImageSettledAsync(system, sam.Caller, started.Id);
        await Assert.That(kept.Image!.State).IsEqualTo(ImportImageState.Kept);
    }

    [Test]
    public async Task A_relative_image_address_is_resolved_against_the_pages_final_address()
    {
        var (system, sam) = await StartAsync();
        await using var _ = system;
        var final = new Uri("https://www.recipes.example/a/b/pancakes");
        var resolved = new Uri("https://www.recipes.example/a/img/pancake.jpg");
        system.Fake<FakePageFetcher>().ServeImage(resolved, Bytes);

        var import = await ImportedAsync(
            system,
            sam,
            ImportsSystem.Pancakes() with
            {
                ImageUrl = "../img/pancake.jpg",
            },
            final,
            servePicture: false
        );

        await Assert.That(import.Image!.State).IsEqualTo(ImportImageState.Kept);
        await Assert
            .That(system.Fake<FakePageFetcher>().ImagesRequested)
            .IsEquivalentTo([resolved]);
    }

    [Test]
    [Arguments(ImportFailure.BlockedAddress, ImportImageFailure.BlockedAddress)]
    [Arguments(ImportFailure.NotAllowedByRobots, ImportImageFailure.NotAllowedByRobots)]
    [Arguments(ImportFailure.TooLarge, ImportImageFailure.TooLarge)]
    [Arguments(ImportFailure.TimedOut, ImportImageFailure.TimedOut)]
    [Arguments(ImportFailure.Unreachable, ImportImageFailure.Unreachable)]
    [Arguments(ImportFailure.BadStatus, ImportImageFailure.BadStatus)]
    [Arguments(ImportFailure.NotAWebPage, ImportImageFailure.NotAnImage)]
    public async Task An_image_the_fetcher_refuses_leaves_the_draft_intact_with_the_reason_and_stores_nothing(
        ImportFailure refused,
        ImportImageFailure reason
    )
    {
        var (system, sam) = await StartAsync();
        await using var _ = system;
        system.Fake<FakePageFetcher>().RefuseImage(Picture, refused);

        var import = await ImportedAsync(system, sam, servePicture: false);

        await AssertNoPictureAsync(system, import, reason);
    }

    [Test]
    [Arguments("data:image/png;base64,AAAA")]
    [Arguments("ftp://recipes.example/p.jpg")]
    [Arguments("javascript:alert(1)")]
    [Arguments("https://user:secret@recipes.example/p.jpg")]
    public async Task An_image_address_that_is_not_plain_http_or_https_is_never_fetched(
        string address
    )
    {
        var (system, sam) = await StartAsync();
        await using var _ = system;

        var import = await ImportedAsync(
            system,
            sam,
            ImportsSystem.Pancakes() with
            {
                ImageUrl = address,
            }
        );

        await AssertNoPictureAsync(system, import, ImportImageFailure.NotAnAddress);
        await Assert.That(system.Fake<FakePageFetcher>().ImagesRequested).IsEmpty();
    }

    [Test]
    public async Task Bytes_the_decoder_will_not_read_are_not_kept()
    {
        var (system, sam) = await StartAsync();
        await using var _ = system;
        system.Fake<FakeImageProcessor>().Facts = null;

        var import = await ImportedAsync(system, sam);

        await AssertNoPictureAsync(system, import, ImportImageFailure.NotAnImage);
    }

    [Test]
    public async Task A_decoder_refusal_for_size_or_features_is_recorded_as_such()
    {
        var (system, sam) = await StartAsync();
        await using var _ = system;
        system.Fake<FakeImageProcessor>().FactsRefusal = ImageRefusal.TooLarge;

        var import = await ImportedAsync(system, sam);

        await AssertNoPictureAsync(system, import, ImportImageFailure.TooLarge);
    }

    [Test]
    public async Task A_format_that_recipe_photos_do_not_take_is_not_kept()
    {
        var (system, sam) = await StartAsync(Facts(format: ImageFormat.Gif));
        await using var _ = system;

        var import = await ImportedAsync(system, sam);

        await AssertNoPictureAsync(system, import, ImportImageFailure.Unsupported);
    }

    [Test]
    [Arguments(199, 150)]
    [Arguments(16, 16)]
    [Arguments(1, 199)]
    public async Task A_picture_shorter_than_200_pixels_on_its_longest_edge_is_treated_as_no_picture(
        int width,
        int height
    )
    {
        var (system, sam) = await StartAsync(Facts(width, height));
        await using var _ = system;

        var import = await ImportedAsync(system, sam);

        await AssertNoPictureAsync(system, import, ImportImageFailure.TooSmall);
    }

    [Test]
    public async Task A_picture_of_exactly_200_pixels_on_its_longest_edge_is_kept()
    {
        var (system, sam) = await StartAsync(Facts(200, 10));
        await using var _ = system;

        var import = await ImportedAsync(system, sam);

        await Assert.That(import.Image!.State).IsEqualTo(ImportImageState.Kept);
    }

    [Test]
    public async Task A_picture_the_encoder_cannot_make_a_preview_of_is_not_kept_and_nothing_is_stored()
    {
        var (system, sam) = await StartAsync();
        await using var _ = system;
        system.Fake<FakeImageProcessor>().RefusesEverything = true;

        var import = await ImportedAsync(system, sam);

        await AssertNoPictureAsync(system, import, ImportImageFailure.NotAnImage);
    }

    [Test]
    public async Task A_blob_store_that_fails_midway_ends_as_no_picture_and_drops_what_was_stored()
    {
        var system = await ImportsSystem.StartAsync(replace: services =>
            services.AddSingleton<IBlobStore>(sp => new FailingBlobStore(
                sp.GetRequiredService<InMemoryBlobStore>(),
                storesBeforeFailing: 2
            ))
        );
        await using var _ = system;
        system.Fake<FakeImageProcessor>().Facts = Facts();
        var sam = await SignedUpAccount.RegisterAsync(system, "sam@example.com", "Sam");

        var import = await ImportedAsync(system, sam);

        await Assert.That(import.Status).IsEqualTo(ImportStatus.Drafted);
        await Assert.That(import.Image!.State).IsEqualTo(ImportImageState.Failed);
        await Assert.That(import.Image.Failure).IsEqualTo(ImportImageFailure.Unavailable);
        await Assert.That(system.Fake<InMemoryBlobStore>().Count).IsEqualTo(1);
    }

    private static async Task AssertNoPictureAsync(
        SpecSystem system,
        Import import,
        ImportImageFailure reason
    )
    {
        await Assert.That(import.Status).IsEqualTo(ImportStatus.Drafted);
        await Assert.That(import.Draft!.Title).IsEqualTo("Buttermilk Pancakes");
        await Assert.That(import.Image!.State).IsEqualTo(ImportImageState.Failed);
        await Assert.That(import.Image.Failure).IsEqualTo(reason);
        await Assert.That(import.Image.Blobs).IsEmpty();
        await Assert.That(system.Fake<InMemoryBlobStore>().Count).IsEqualTo(1);
    }

    [Test]
    public async Task Saving_with_keep_photo_makes_the_kept_original_the_recipes_photo_and_makes_its_variants()
    {
        var (system, sam) = await StartAsync();
        await using var _ = system;
        var import = await ImportedAsync(system, sam);

        var saved = await system.Send<Result<Recipe>>(Reviewed(sam, import.Id));

        await Assert.That(saved.Value.Photo!.State).IsEqualTo(RecipePhotoState.Processing);
        var recipe = await RecipeAsync(system, sam, saved.Value.Id);
        var photo = recipe.Photo!;
        await Assert.That(photo.State).IsEqualTo(RecipePhotoState.Ready);
        await Assert.That(photo.Original).IsEqualTo(import.Image!.Original!.Value);
        await Assert.That((photo.Width, photo.Height)).IsEqualTo((1200, 800));
        await Assert.That(photo.Variants).IsNotEmpty();
        var after = await ReadAsync(system, sam, import.Id);
        await Assert.That(after.Status).IsEqualTo(ImportStatus.Saved);
        await Assert.That(after.Image).IsNull();
        var blobs = system.Fake<InMemoryBlobStore>();
        await WaitForAsync(() => blobs.Count == 1 + photo.Blobs.Count);
        await Assert.That(blobs.Count).IsEqualTo(1 + photo.Blobs.Count);
        await Assert
            .That(await blobs.ReadAsync(sam.Caller.HouseholdId, import.Image.Preview!.Value))
            .IsNull();
    }

    [Test]
    public async Task Saving_without_keep_photo_removes_the_picture_and_its_preview_and_makes_no_photo()
    {
        var (system, sam) = await StartAsync();
        await using var _ = system;
        var import = await ImportedAsync(system, sam);

        var saved = await system.Send<Result<Recipe>>(Reviewed(sam, import.Id, keepPhoto: false));

        await Assert.That(saved.Value.Photo).IsNull();
        var blobs = system.Fake<InMemoryBlobStore>();
        await WaitForAsync(() => blobs.Count == 1);
        await Assert.That(blobs.Count).IsEqualTo(1);
        await Assert.That((await RecipeAsync(system, sam, saved.Value.Id)).Photo).IsNull();
        await Assert.That((await ReadAsync(system, sam, import.Id)).Image).IsNull();
    }

    [Test]
    public async Task Saving_an_import_whose_photo_failed_makes_a_recipe_without_a_photo()
    {
        var (system, sam) = await StartAsync();
        await using var _ = system;
        system.Fake<FakePageFetcher>().RefuseImage(Picture, ImportFailure.BadStatus);
        var import = await ImportedAsync(system, sam, servePicture: false);

        var saved = await system.Send<Result<Recipe>>(Reviewed(sam, import.Id));

        await Assert.That(saved.IsSuccess).IsTrue();
        await Assert.That(saved.Value.Photo).IsNull();
    }

    [Test]
    public async Task Saving_while_the_photo_is_still_being_fetched_makes_no_photo_and_the_late_fetch_stores_nothing()
    {
        var (system, sam) = await StartAsync();
        await using var _ = system;
        var fetcher = system.Fake<FakePageFetcher>();
        var release = fetcher.HoldImages();
        var page = ImportsSystem.PageOf("<html>Pancakes</html>");
        fetcher.Serve(ImportsSystem.Page, page);
        system.Fake<FakeRecipePageReader>().Serve(page.FinalUrl, ImportsSystem.Pancakes());
        fetcher.ServeImage(Picture, Bytes);
        var started = await ImportsSystem.StartedAsync(system, sam.Caller, ImportsSystem.Page);
        var drafted = await ImportsSystem.SettledAsync(system, sam.Caller, started.Id);
        await Assert.That(drafted.Image!.State).IsEqualTo(ImportImageState.Fetching);

        var saved = await system.Send<Result<Recipe>>(Reviewed(sam, drafted.Id));
        release();
        await WaitForAsync(() => fetcher.ImagesRequested.Count == 1);
        await Task.Delay(300);

        await Assert.That(saved.IsSuccess).IsTrue();
        await Assert.That(saved.Value.Photo).IsNull();
        await Assert.That((await RecipeAsync(system, sam, saved.Value.Id)).Photo).IsNull();
        await Assert.That((await ReadAsync(system, sam, drafted.Id)).Image).IsNull();
        await WaitForAsync(() => system.Fake<InMemoryBlobStore>().Count == 1);
        await Assert.That(system.Fake<InMemoryBlobStore>().Count).IsEqualTo(1);
    }

    [Test]
    public async Task Discarding_an_import_removes_its_picture_and_preview_with_its_snapshot()
    {
        var (system, sam) = await StartAsync();
        await using var _ = system;
        var import = await ImportedAsync(system, sam);
        var blobs = system.Fake<InMemoryBlobStore>();
        await Assert.That(blobs.Count).IsEqualTo(3);

        var discarded = await system.Send<Result>(new DiscardImport(sam.Caller, import.Id));

        await Assert.That(discarded.IsSuccess).IsTrue();
        await WaitForAsync(() => blobs.Count == 0);
        await Assert.That(blobs.Count).IsEqualTo(0);
        var after = await ReadAsync(system, sam, import.Id);
        await Assert.That(after.Status).IsEqualTo(ImportStatus.Discarded);
        await Assert.That(after.Image).IsNull();
    }

    [Test]
    public async Task Discarding_while_the_photo_is_still_being_fetched_leaves_nothing_behind()
    {
        var (system, sam) = await StartAsync();
        await using var _ = system;
        var fetcher = system.Fake<FakePageFetcher>();
        var release = fetcher.HoldImages();
        var page = ImportsSystem.PageOf("<html>Pancakes</html>");
        fetcher.Serve(ImportsSystem.Page, page);
        system.Fake<FakeRecipePageReader>().Serve(page.FinalUrl, ImportsSystem.Pancakes());
        fetcher.ServeImage(Picture, Bytes);
        var started = await ImportsSystem.StartedAsync(system, sam.Caller, ImportsSystem.Page);
        await ImportsSystem.SettledAsync(system, sam.Caller, started.Id);

        await system.Send<Result>(new DiscardImport(sam.Caller, started.Id));
        release();
        await WaitForAsync(() => fetcher.ImagesRequested.Count == 1);
        await Task.Delay(300);

        var blobs = system.Fake<InMemoryBlobStore>();
        await WaitForAsync(() => blobs.Count == 0);
        await Assert.That(blobs.Count).IsEqualTo(0);
    }

    [Test]
    public async Task Deleting_the_recipe_removes_the_photo_the_snapshot_and_everything_the_import_held()
    {
        var (system, sam) = await StartAsync();
        await using var _ = system;
        var import = await ImportedAsync(system, sam);
        var saved = await system.Send<Result<Recipe>>(Reviewed(sam, import.Id));
        await RecipeAsync(system, sam, saved.Value.Id);

        var deleted = await system.Send<Result>(new DeleteRecipe(sam.Caller, saved.Value.Id));

        await Assert.That(deleted.IsSuccess).IsTrue();
        var blobs = system.Fake<InMemoryBlobStore>();
        await WaitForAsync(() => blobs.Count == 0);
        await Assert.That(blobs.Count).IsEqualTo(0);
    }

    [Test]
    public async Task A_second_fetch_message_for_the_same_import_does_nothing()
    {
        var (system, sam) = await StartAsync();
        await using var _ = system;
        var import = await ImportedAsync(system, sam);

        await system.Send(new FetchImportImage(sam.Caller, import.Id));
        await system.Send(new FetchImportImage(sam.Caller, import.Id));

        var after = await ReadAsync(system, sam, import.Id);
        await Assert.That(after.Image).IsEqualTo(import.Image);
        await Assert.That(system.Fake<FakePageFetcher>().ImagesRequested.Count).IsEqualTo(1);
        await Assert.That(system.Fake<InMemoryBlobStore>().Count).IsEqualTo(3);
    }

    [Test]
    public async Task Drafting_the_same_import_again_does_not_fetch_the_photo_again()
    {
        var (system, sam) = await StartAsync();
        await using var _ = system;
        var import = await ImportedAsync(system, sam);

        await system.Send(new DraftImport(sam.Caller, import.Id));
        await Task.Delay(300);

        await Assert.That(system.Fake<FakePageFetcher>().ImagesRequested.Count).IsEqualTo(1);
        await Assert.That(system.Fake<InMemoryBlobStore>().Count).IsEqualTo(3);
        await Assert.That((await ReadAsync(system, sam, import.Id)).Image).IsEqualTo(import.Image);
    }

    [Test]
    public async Task Another_household_cannot_read_an_imports_picture_and_an_import_without_one_has_none()
    {
        var (system, sam) = await StartAsync();
        await using var _ = system;
        var kim = await SignedUpAccount.RegisterAsync(system, "kim@example.com", "Kim");
        var import = await ImportedAsync(system, sam);

        var theirs = await system.Send<Result<KungFood.Domain.Blobs.Blob>>(
            new GetImportImage(kim.Caller, import.Id)
        );
        var read = await system.Send<Result<Import>>(new GetImport(kim.Caller, import.Id));
        var none = await system.Send<Result<KungFood.Domain.Blobs.Blob>>(
            new GetImportImage(sam.Caller, Guid.NewGuid())
        );

        await Assert.That(theirs.HasError<NoSuchImport>()).IsTrue();
        await Assert.That(read.HasError<NoSuchImport>()).IsTrue();
        await Assert.That(none.HasError<NoSuchImport>()).IsTrue();
    }

    [Test]
    public async Task An_import_with_no_kept_picture_has_no_image_to_read()
    {
        var (system, sam) = await StartAsync();
        await using var _ = system;
        system.Fake<FakePageFetcher>().RefuseImage(Picture, ImportFailure.BadStatus);
        var import = await ImportedAsync(system, sam, servePicture: false);

        var read = await system.Send<Result<KungFood.Domain.Blobs.Blob>>(
            new GetImportImage(sam.Caller, import.Id)
        );

        await Assert.That(read.HasError<NoSuchImportImage>()).IsTrue();
    }

    [Test]
    public async Task Saving_another_households_import_never_reaches_its_picture()
    {
        var (system, sam) = await StartAsync();
        await using var _ = system;
        var kim = await SignedUpAccount.RegisterAsync(system, "kim@example.com", "Kim");
        var import = await ImportedAsync(system, sam);

        var refused = await system.Send<Result<Recipe>>(Reviewed(kim, import.Id));

        await Assert.That(refused.HasError<NoSuchImport>()).IsTrue();
        await Assert
            .That((await ReadAsync(system, sam, import.Id)).Image!.State)
            .IsEqualTo(ImportImageState.Kept);
    }

    [Test]
    public async Task A_page_with_no_image_address_has_no_image_state_and_fetches_nothing()
    {
        var (system, sam) = await StartAsync();
        await using var _ = system;

        var import = await ImportedAsync(
            system,
            sam,
            ImportsSystem.Pancakes() with
            {
                ImageUrl = null,
            }
        );

        await Assert.That(import.Image).IsNull();
        await Assert.That(system.Fake<FakePageFetcher>().ImagesRequested).IsEmpty();
    }

    [Test]
    public async Task Pasted_text_has_no_page_photo_and_fetches_nothing()
    {
        var (system, sam) = await StartAsync();
        await using var _ = system;

        var started = await system.Send<Result<Import>>(
            new StartImport(
                sam.Caller,
                null,
                "Stew\n\nIngredients\n2 tbsp oil\n\nMethod\n1. Heat.\n"
            )
        );
        var import = await ImportsSystem.SettledAsync(system, sam.Caller, started.Value.Id);

        await Assert.That(import.Image).IsNull();
        await Assert.That(system.Fake<FakePageFetcher>().ImagesRequested).IsEmpty();
    }

    private static async Task WaitForAsync(Func<bool> condition)
    {
        var deadline = DateTime.UtcNow.AddSeconds(15);
        while (!condition() && DateTime.UtcNow < deadline)
            await Task.Delay(20);
    }
}
