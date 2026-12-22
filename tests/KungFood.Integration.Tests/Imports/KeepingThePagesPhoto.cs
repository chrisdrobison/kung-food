using System.Text;
using FluentResults;
using KungFood.Application.Imports;
using KungFood.Application.Recipes;
using KungFood.Domain.Blobs;
using KungFood.Domain.Households;
using KungFood.Domain.Images;
using KungFood.Domain.Imports;
using KungFood.Domain.RecipePhotos;
using KungFood.Domain.Recipes;
using KungFood.Integration.Tests.UseCases;
using KungFood.Repositories;
using KungFood.Testing;

namespace KungFood.Integration.Tests.Imports;

public class KeepingThePagesPhoto
{
    [ClassDataSource<UseCaseSystem>(Shared = SharedType.PerTestSession)]
    public required UseCaseSystem App { get; init; }

    private static readonly string[] Eggs = ["1 1/2 cups flour, sifted", "2 eggs"];

    private static readonly string[] Steps = ["Whisk.", "Fry."];

    // A 1 by 1 picture in a format recipe photos do not take.
    private static readonly byte[] Gif =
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

    private Uri ServePicture(byte[] picture)
    {
        var url = App.Pages.CreateUrl("p.jpg");
        App.Pages.ServeImage(url, picture);
        return url;
    }

    /// <summary>Serves a recipe page naming the picture, at its own final address unless given.</summary>
    private Uri ServePage(string? image, Uri? final = null)
    {
        var page = App.Pages.CreateUrl();
        App.Pages.Serve(
            page,
            new FetchedPage(
                Encoding.UTF8.GetBytes(
                    RecipePageHtml.BuildRecipePage("Buttermilk Pancakes", Eggs, Steps, image: image)
                ),
                final ?? page,
                "text/html"
            )
        );
        return page;
    }

    private async Task<Import> ImportPageAsync(
        Caller sam,
        Uri picture,
        string? image = null,
        Uri? final = null
    )
    {
        var page = ServePage(image ?? picture.AbsoluteUri, final);
        var started = await ImportScenes.StartImportAsync(App, sam, page);
        return await WaitUntilImageSettledAsync(sam, started.Id);
    }

    /// <summary>Waits until the import is drafted and its photo fetch has ended.</summary>
    private async Task<Import> WaitUntilImageSettledAsync(Caller who, Guid importId)
    {
        Import? read = null;
        await Eventually.MustHoldAsync(
            async () =>
            {
                read = await ImportScenes.ReadAsync(App, who, importId);
                return read.Status is not (ImportStatus.Queued or ImportStatus.Fetched)
                    && read.Image?.State != ImportImageState.Fetching;
            },
            $"import {importId} to be drafted with its photo no longer being fetched"
        );
        return read!;
    }

    private static CreateRecipe CreateReviewedRecipe(
        Caller sam,
        Guid importId,
        bool keepPhoto = true
    ) =>
        new(
            sam,
            "Pancakes",
            [
                new IngredientGroupInput(
                    null,
                    [new IngredientLineInput("2 eggs", 2, 1, null, "eggs", null)]
                ),
            ],
            [new StepGroupInput(null, [new("Whisk.")])],
            importId,
            KeepPhoto: keepPhoto
        );

    private async Task<Recipe> GetRecipeAsync(Caller who, Guid recipeId)
    {
        Recipe? recipe = null;
        await Eventually.MustHoldAsync(
            async () =>
            {
                recipe = (await App.Send<Result<Recipe>>(new GetRecipe(who, recipeId))).Value;
                return recipe.Photo is not { State: RecipePhotoState.Processing };
            },
            $"the photo of recipe {recipeId} to stop processing"
        );
        return recipe!;
    }

    private Task<bool> WaitForBlobCountAsync(Caller who, int expected) =>
        Eventually.Is(() => Task.FromResult(App.Blobs.CountHeldBlobs(who.HouseholdId) == expected));

    /// <summary>Waits until the late fetch has stored its picture and preview.</summary>
    private Task<bool> WaitForLateFetchAsync(Caller who) =>
        Eventually.Is(() => Task.FromResult(App.Blobs.CountStores(who.HouseholdId) >= 3));

    private static async Task AssertNeverAsync(Func<bool> happened) =>
        await Assert
            .That(await Eventually.Is(() => Task.FromResult(happened()), seconds: 1))
            .IsFalse();

    private async Task AssertNoPictureAsync(Caller sam, Import import, ImportImageFailure reason)
    {
        await Assert.That(import.Status).IsEqualTo(ImportStatus.Drafted);
        await Assert.That(import.Draft!.Title).IsEqualTo("Buttermilk Pancakes");
        await Assert.That(import.Image!.State).IsEqualTo(ImportImageState.Failed);
        await Assert.That(import.Image.Failure).IsEqualTo(reason);
        await Assert.That(import.Image.Blobs).IsEmpty();
        await Assert.That(App.Blobs.CountHeldBlobs(sam.HouseholdId)).IsEqualTo(1);
    }

    [Test]
    public async Task A_page_with_an_image_ends_with_a_kept_picture_and_a_small_preview_beside_the_draft()
    {
        var sam = await App.CreateHouseholdAsync();
        var bytes = GeneratedPictures.CreatePng(1200, 800);

        var import = await ImportPageAsync(sam, ServePicture(bytes));

        await Assert.That(import.Status).IsEqualTo(ImportStatus.Drafted);
        await Assert.That(import.Draft).IsNotNull();
        var image = import.Image!;
        await Assert.That(image.State).IsEqualTo(ImportImageState.Kept);
        await Assert
            .That((image.Format, image.Width, image.Height))
            .IsEqualTo((ImageFormat.Png, 1200, 800));
        await Assert.That(App.Blobs.CountHeldBlobs(sam.HouseholdId)).IsEqualTo(3);
        var original = await App.UsePortAsync<IBlobStore, Blob?>(blobs =>
            blobs.ReadAsync(sam.HouseholdId, image.Original!.Value)
        );
        await Assert.That(original!.Content).IsEquivalentTo(bytes);
        var preview = (await App.Send<Result<Blob>>(new GetImportImage(sam, import.Id))).Value;
        await Assert.That(preview.ContentType).IsEqualTo("image/webp");
        var requested = App.Images.GetScript(bytes).Requests.Single();
        await Assert
            .That((requested.Format, requested.MaxEdge))
            .IsEqualTo((ImageVariantFormat.WebP, 640));
    }

    [Test]
    public async Task The_draft_is_offered_before_the_picture_arrives_and_the_state_is_fetching_until_it_does()
    {
        var sam = await App.CreateHouseholdAsync();
        var picture = ServePicture(GeneratedPictures.CreatePng(1200, 800));
        var release = App.Pages.HoldImage(picture);

        var started = await ImportScenes.StartImportAsync(App, sam, ServePage(picture.AbsoluteUri));
        var drafted = await ImportScenes.WaitUntilSettledAsync(App, sam, started.Id);

        await Assert.That(drafted.Status).IsEqualTo(ImportStatus.Drafted);
        await Assert.That(drafted.Image!.State).IsEqualTo(ImportImageState.Fetching);
        var early = await App.Send<Result<Blob>>(new GetImportImage(sam, started.Id));
        await Assert.That(early.HasError<NoSuchImportImage>()).IsTrue();
        release();
        var kept = await WaitUntilImageSettledAsync(sam, started.Id);
        await Assert.That(kept.Image!.State).IsEqualTo(ImportImageState.Kept);
        var preview = await App.Send<Result<Blob>>(new GetImportImage(sam, started.Id));
        await Assert.That(preview.IsSuccess).IsTrue();
    }

    [Test]
    public async Task A_relative_image_address_is_resolved_against_the_pages_final_address()
    {
        var sam = await App.CreateHouseholdAsync();
        var site = $"https://www.recipes.example/{Guid.NewGuid():N}";
        var final = new Uri($"{site}/a/b/pancakes");
        var resolved = new Uri($"{site}/a/img/pancake.jpg");
        App.Pages.ServeImage(resolved, GeneratedPictures.CreatePng(1200, 800));
        var page = ServePage("../img/pancake.jpg", final);

        var started = await ImportScenes.StartImportAsync(App, sam, page);
        var import = await WaitUntilImageSettledAsync(sam, started.Id);

        await Assert.That(import.Image!.State).IsEqualTo(ImportImageState.Kept);
        await Assert.That(App.Pages.CountImageRequests(resolved)).IsEqualTo(1);
        await Assert
            .That(App.Pages.CountImageRequests(new Uri(page, "../img/pancake.jpg")))
            .IsEqualTo(0);
    }

    [Test]
    [Arguments(ImportFailure.BlockedAddress, ImportImageFailure.BlockedAddress)]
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
        var sam = await App.CreateHouseholdAsync();
        var picture = App.Pages.CreateUrl("p.jpg");
        App.Pages.RefuseImage(picture, refused);

        var import = await ImportPageAsync(sam, picture);

        await AssertNoPictureAsync(sam, import, reason);
    }

    [Test]
    public async Task Bytes_the_decoder_will_not_read_are_not_kept()
    {
        var sam = await App.CreateHouseholdAsync();
        var text = Encoding.UTF8.GetBytes(
            $"This is a recipe, not a photograph. {Guid.NewGuid():N}"
        );

        var import = await ImportPageAsync(sam, ServePicture(text));

        await AssertNoPictureAsync(sam, import, ImportImageFailure.NotAnImage);
    }

    [Test]
    public async Task A_decoder_refusal_for_size_or_features_is_recorded_as_such()
    {
        var sam = await App.CreateHouseholdAsync();
        var bytes = GeneratedPictures.CreatePng(1200, 800);
        App.Images.GetScript(bytes).FactsRefusal = ImageRefusal.TooLarge;

        var import = await ImportPageAsync(sam, ServePicture(bytes));

        await AssertNoPictureAsync(sam, import, ImportImageFailure.TooLarge);
    }

    [Test]
    public async Task A_format_that_recipe_photos_do_not_take_is_not_kept()
    {
        var sam = await App.CreateHouseholdAsync();

        var import = await ImportPageAsync(sam, ServePicture(Gif));

        await AssertNoPictureAsync(sam, import, ImportImageFailure.Unsupported);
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
        var sam = await App.CreateHouseholdAsync();

        var import = await ImportPageAsync(
            sam,
            ServePicture(HostileImages.CreateCompressiblePng(width, height))
        );

        await AssertNoPictureAsync(sam, import, ImportImageFailure.TooSmall);
    }

    [Test]
    public async Task A_picture_of_exactly_200_pixels_on_its_longest_edge_is_kept()
    {
        var sam = await App.CreateHouseholdAsync();

        var import = await ImportPageAsync(
            sam,
            ServePicture(HostileImages.CreateCompressiblePng(200, 10))
        );

        await Assert.That(import.Image!.State).IsEqualTo(ImportImageState.Kept);
    }

    [Test]
    public async Task A_picture_the_encoder_cannot_make_a_preview_of_is_not_kept_and_nothing_is_stored()
    {
        var sam = await App.CreateHouseholdAsync();
        var bytes = GeneratedPictures.CreatePng(1200, 800);
        App.Images.GetScript(bytes).VariantRefusal = ImageRefusal.Damaged;

        var import = await ImportPageAsync(sam, ServePicture(bytes));

        await AssertNoPictureAsync(sam, import, ImportImageFailure.NotAnImage);
    }

    [Test]
    public async Task A_blob_store_that_fails_midway_ends_as_no_picture_and_drops_what_was_stored()
    {
        var sam = await App.CreateHouseholdAsync();
        App.Blobs.FailStoresAfter(sam.HouseholdId, 2);

        var import = await ImportPageAsync(
            sam,
            ServePicture(GeneratedPictures.CreatePng(1200, 800))
        );

        await Assert.That(import.Status).IsEqualTo(ImportStatus.Drafted);
        await Assert.That(import.Image!.State).IsEqualTo(ImportImageState.Failed);
        await Assert.That(import.Image.Failure).IsEqualTo(ImportImageFailure.Unavailable);
        await Assert.That(await WaitForBlobCountAsync(sam, 1)).IsTrue();
    }

    [Test]
    public async Task Saving_with_keep_photo_makes_the_kept_original_the_recipes_photo_and_makes_its_variants()
    {
        var sam = await App.CreateHouseholdAsync();
        var import = await ImportPageAsync(
            sam,
            ServePicture(GeneratedPictures.CreatePng(1200, 800))
        );

        var saved = await App.Send<Result<Recipe>>(CreateReviewedRecipe(sam, import.Id));

        await Assert.That(saved.Value.Photo!.State).IsEqualTo(RecipePhotoState.Processing);
        var recipe = await GetRecipeAsync(sam, saved.Value.Id);
        var photo = recipe.Photo!;
        await Assert.That(photo.State).IsEqualTo(RecipePhotoState.Ready);
        await Assert.That(photo.Original).IsEqualTo(import.Image!.Original!.Value);
        await Assert.That((photo.Width, photo.Height)).IsEqualTo((1200, 800));
        await Assert.That(photo.Variants).IsNotEmpty();
        var after = await ImportScenes.ReadAsync(App, sam, import.Id);
        await Assert.That(after.Status).IsEqualTo(ImportStatus.Saved);
        await Assert.That(after.Image).IsNull();
        await Assert.That(await WaitForBlobCountAsync(sam, 1 + photo.Blobs.Count)).IsTrue();
        var preview = await App.UsePortAsync<IBlobStore, Blob?>(blobs =>
            blobs.ReadAsync(sam.HouseholdId, import.Image.Preview!.Value)
        );
        await Assert.That(preview).IsNull();
    }

    [Test]
    public async Task Saving_without_keep_photo_removes_the_picture_and_its_preview_and_makes_no_photo()
    {
        var sam = await App.CreateHouseholdAsync();
        var import = await ImportPageAsync(
            sam,
            ServePicture(GeneratedPictures.CreatePng(1200, 800))
        );

        var saved = await App.Send<Result<Recipe>>(
            CreateReviewedRecipe(sam, import.Id, keepPhoto: false)
        );

        await Assert.That(saved.Value.Photo).IsNull();
        await Assert.That(await WaitForBlobCountAsync(sam, 1)).IsTrue();
        await Assert.That((await GetRecipeAsync(sam, saved.Value.Id)).Photo).IsNull();
        await Assert.That((await ImportScenes.ReadAsync(App, sam, import.Id)).Image).IsNull();
    }

    [Test]
    public async Task Saving_an_import_whose_photo_failed_makes_a_recipe_without_a_photo()
    {
        var sam = await App.CreateHouseholdAsync();
        var picture = App.Pages.CreateUrl("p.jpg");
        App.Pages.RefuseImage(picture, ImportFailure.BadStatus);
        var import = await ImportPageAsync(sam, picture);

        var saved = await App.Send<Result<Recipe>>(CreateReviewedRecipe(sam, import.Id));

        await Assert.That(saved.IsSuccess).IsTrue();
        await Assert.That(saved.Value.Photo).IsNull();
    }

    [Test]
    public async Task Saving_while_the_photo_is_still_being_fetched_makes_no_photo_and_the_late_fetch_stores_nothing()
    {
        var sam = await App.CreateHouseholdAsync();
        var picture = ServePicture(GeneratedPictures.CreatePng(1200, 800));
        var release = App.Pages.HoldImage(picture);
        var started = await ImportScenes.StartImportAsync(App, sam, ServePage(picture.AbsoluteUri));
        var drafted = await ImportScenes.WaitUntilSettledAsync(App, sam, started.Id);
        await Assert.That(drafted.Image!.State).IsEqualTo(ImportImageState.Fetching);
        await Assert
            .That(
                await Eventually.Is(() =>
                    Task.FromResult(App.Pages.CountImageRequests(picture) == 1)
                )
            )
            .IsTrue();

        var saved = await App.Send<Result<Recipe>>(CreateReviewedRecipe(sam, drafted.Id));
        release();
        await Assert.That(await WaitForLateFetchAsync(sam)).IsTrue();

        await Assert.That(saved.IsSuccess).IsTrue();
        await Assert.That(saved.Value.Photo).IsNull();
        await Assert.That((await GetRecipeAsync(sam, saved.Value.Id)).Photo).IsNull();
        await Assert.That((await ImportScenes.ReadAsync(App, sam, drafted.Id)).Image).IsNull();
        await Assert.That(await WaitForBlobCountAsync(sam, 1)).IsTrue();
    }

    [Test]
    public async Task Discarding_an_import_removes_its_picture_and_preview_with_its_snapshot()
    {
        var sam = await App.CreateHouseholdAsync();
        var import = await ImportPageAsync(
            sam,
            ServePicture(GeneratedPictures.CreatePng(1200, 800))
        );
        await Assert.That(App.Blobs.CountHeldBlobs(sam.HouseholdId)).IsEqualTo(3);

        var discarded = await App.Send<Result>(new DiscardImport(sam, import.Id));

        await Assert.That(discarded.IsSuccess).IsTrue();
        await Assert.That(await WaitForBlobCountAsync(sam, 0)).IsTrue();
        var after = await ImportScenes.ReadAsync(App, sam, import.Id);
        await Assert.That(after.Status).IsEqualTo(ImportStatus.Discarded);
        await Assert.That(after.Image).IsNull();
    }

    [Test]
    public async Task Discarding_while_the_photo_is_still_being_fetched_leaves_nothing_behind()
    {
        var sam = await App.CreateHouseholdAsync();
        var picture = ServePicture(GeneratedPictures.CreatePng(1200, 800));
        var release = App.Pages.HoldImage(picture);
        var started = await ImportScenes.StartImportAsync(App, sam, ServePage(picture.AbsoluteUri));
        await ImportScenes.WaitUntilSettledAsync(App, sam, started.Id);
        await Assert
            .That(
                await Eventually.Is(() =>
                    Task.FromResult(App.Pages.CountImageRequests(picture) == 1)
                )
            )
            .IsTrue();

        await App.Send<Result>(new DiscardImport(sam, started.Id));
        release();
        await Assert.That(await WaitForLateFetchAsync(sam)).IsTrue();

        await Assert.That(await WaitForBlobCountAsync(sam, 0)).IsTrue();
    }

    [Test]
    public async Task Deleting_the_recipe_removes_the_photo_the_snapshot_and_everything_the_import_held()
    {
        var sam = await App.CreateHouseholdAsync();
        var import = await ImportPageAsync(
            sam,
            ServePicture(GeneratedPictures.CreatePng(1200, 800))
        );
        var saved = await App.Send<Result<Recipe>>(CreateReviewedRecipe(sam, import.Id));
        await GetRecipeAsync(sam, saved.Value.Id);

        var deleted = await App.Send<Result>(new DeleteRecipe(sam, saved.Value.Id));

        await Assert.That(deleted.IsSuccess).IsTrue();
        await Assert.That(await WaitForBlobCountAsync(sam, 0)).IsTrue();
    }

    [Test]
    public async Task A_second_fetch_message_for_the_same_import_does_nothing()
    {
        var sam = await App.CreateHouseholdAsync();
        var picture = ServePicture(GeneratedPictures.CreatePng(1200, 800));
        var import = await ImportPageAsync(sam, picture);

        await App.Send(new FetchImportImage(sam, import.Id));
        await App.Send(new FetchImportImage(sam, import.Id));

        var after = await ImportScenes.ReadAsync(App, sam, import.Id);
        await Assert.That(after.Image).IsEqualTo(import.Image);
        await Assert.That(App.Pages.CountImageRequests(picture)).IsEqualTo(1);
        await Assert.That(App.Blobs.CountHeldBlobs(sam.HouseholdId)).IsEqualTo(3);
    }

    [Test]
    public async Task Drafting_the_same_import_again_does_not_fetch_the_photo_again()
    {
        var sam = await App.CreateHouseholdAsync();
        var picture = ServePicture(GeneratedPictures.CreatePng(1200, 800));
        var import = await ImportPageAsync(sam, picture);

        await App.Send(new BuildImportDraft(sam, import.Id));
        await AssertNeverAsync(() => App.Pages.CountImageRequests(picture) > 1);

        await Assert.That(App.Pages.CountImageRequests(picture)).IsEqualTo(1);
        await Assert.That(App.Blobs.CountHeldBlobs(sam.HouseholdId)).IsEqualTo(3);
        await Assert
            .That((await ImportScenes.ReadAsync(App, sam, import.Id)).Image)
            .IsEqualTo(import.Image);
    }

    [Test]
    public async Task Another_household_cannot_read_an_imports_picture_and_an_import_without_one_has_none()
    {
        var (sam, kim) = await App.CreateTwoHouseholdsAsync();
        var import = await ImportPageAsync(
            sam,
            ServePicture(GeneratedPictures.CreatePng(1200, 800))
        );

        var theirs = await App.Send<Result<Blob>>(new GetImportImage(kim, import.Id));
        var read = await App.Send<Result<Import>>(new GetImport(kim, import.Id));
        var none = await App.Send<Result<Blob>>(new GetImportImage(sam, Guid.NewGuid()));

        await Assert.That(theirs.HasError<NoSuchImport>()).IsTrue();
        await Assert.That(read.HasError<NoSuchImport>()).IsTrue();
        await Assert.That(none.HasError<NoSuchImport>()).IsTrue();
    }

    [Test]
    public async Task An_import_with_no_kept_picture_has_no_image_to_read()
    {
        var sam = await App.CreateHouseholdAsync();
        var picture = App.Pages.CreateUrl("p.jpg");
        App.Pages.RefuseImage(picture, ImportFailure.BadStatus);
        var import = await ImportPageAsync(sam, picture);

        var read = await App.Send<Result<Blob>>(new GetImportImage(sam, import.Id));

        await Assert.That(read.HasError<NoSuchImportImage>()).IsTrue();
    }

    [Test]
    public async Task Saving_another_households_import_never_reaches_its_picture()
    {
        var (sam, kim) = await App.CreateTwoHouseholdsAsync();
        var import = await ImportPageAsync(
            sam,
            ServePicture(GeneratedPictures.CreatePng(1200, 800))
        );

        var refused = await App.Send<Result<Recipe>>(CreateReviewedRecipe(kim, import.Id));

        await Assert.That(refused.HasError<NoSuchImport>()).IsTrue();
        await Assert
            .That((await ImportScenes.ReadAsync(App, sam, import.Id)).Image!.State)
            .IsEqualTo(ImportImageState.Kept);
    }

    [Test]
    public async Task A_page_with_no_image_address_has_no_image_state_and_fetches_nothing()
    {
        var sam = await App.CreateHouseholdAsync();
        var started = await ImportScenes.StartImportAsync(App, sam, ServePage(null));

        var import = await ImportScenes.WaitUntilSettledAsync(App, sam, started.Id);

        await Assert.That(import.Status).IsEqualTo(ImportStatus.Drafted);
        await Assert.That(import.Image).IsNull();
        await Assert.That(App.Blobs.CountHeldBlobs(sam.HouseholdId)).IsEqualTo(1);
    }

    [Test]
    public async Task Pasted_text_has_no_page_photo_and_fetches_nothing()
    {
        var sam = await App.CreateHouseholdAsync();

        var started = await App.Send<Result<Import>>(
            new StartImport(sam, null, "Stew\n\nIngredients\n2 tbsp oil\n\nMethod\n1. Heat.\n")
        );
        var import = await ImportScenes.WaitUntilSettledAsync(App, sam, started.Value.Id);

        await Assert.That(import.Image).IsNull();
        await Assert.That(App.Blobs.CountHeldBlobs(sam.HouseholdId)).IsEqualTo(1);
    }
}
