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
using KungFood.Kitchen;
using KungFood.Repositories;
using KungFood.Testing;

namespace KungFood.Integration.Tests.Imports;

public class ImportingAPaprikaFile
{
    [ClassDataSource<UseCaseSystem>(Shared = SharedType.PerTestSession)]
    public required UseCaseSystem App { get; init; }

    private static Dictionary<string, object?> CreatePaprikaDish(
        string title,
        string tag,
        string? photo = null
    )
    {
        var fields = PaprikaFixtures.CreateRecipeFields($"{title} {tag}", photo);
        fields["ingredients"] = $"2 cups red lentils {tag}\n1 tbsp olive oil\n1 onion, diced\nsalt";
        fields["directions"] = $"Rinse the lentils {tag}.\n\nSimmer for 20 minutes.";
        return fields;
    }

    private async Task<Import> ImportFileAsync(
        Caller who,
        byte[] file,
        string name = "recipes.paprikarecipes"
    )
    {
        var started = await App.Send<Result<Import>>(new StartFileImport(who, name, file));
        await Assert.That(started.IsSuccess).IsTrue();
        return await ImportScenes.WaitUntilSettledAsync(App, who, started.Value.Id);
    }

    private async Task<Import> ChooseRecipeAsync(Caller who, Import parent, int index)
    {
        var chosen = await App.Send<Result<IReadOnlyList<Import>>>(
            new ChooseRecipes(who, parent.Id, [index])
        );
        await Assert.That(chosen.IsSuccess).IsTrue();
        return await WaitUntilImageSettledAsync(who, chosen.Value.Single().Id);
    }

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
        Import import,
        bool keepPhoto = true
    ) =>
        new(
            sam,
            import.Draft!.Title!,
            [
                new IngredientGroupInput(
                    null,
                    [new IngredientLineInput("1 tbsp olive oil", 1, 1, "tbsp", "olive oil", null)]
                ),
            ],
            [new StepGroupInput(null, [new("Simmer for 20 minutes.")])],
            import.Id,
            Facts: new RecipeFactsInput(Tags: [.. import.Draft.SuggestedTags]),
            KeepPhoto: keepPhoto
        );

    private Task<bool> IsNoModelAskedAsync(string tag) =>
        Task.FromResult(App.Models.GetAsks(ModelAsk.Mentioning(tag)).Count == 0);

    [Test]
    public async Task A_file_with_several_recipes_waits_for_a_choice_and_lists_what_was_found_and_what_was_not_a_recipe()
    {
        var sam = await App.CreateHouseholdAsync();
        var tag = ImportScenes.CreateUniqueWord();
        var file = PaprikaFixtures.CreateLibraryFromEntries(
            PaprikaFixtures.CreateZipEntry(CreatePaprikaDish("Lentil Soup", tag)),
            ("junk.paprikarecipe", PaprikaFixtures.Gzip("not json")),
            PaprikaFixtures.CreateZipEntry(CreatePaprikaDish("Pear Tart", tag))
        );

        var import = await ImportFileAsync(sam, file);

        await Assert.That(import.Status).IsEqualTo(ImportStatus.NeedsChoice);
        await Assert.That(import.Draft).IsNull();
        var read = await ImportScenes.ReadAsync(App, sam, import.Id);
        await Assert
            .That(read.Found!.Select(f => f.Title))
            .IsEquivalentTo([$"Lentil Soup {tag}", $"Pear Tart {tag}"]);
        await Assert.That(read.Found![0].IngredientLines).IsEqualTo(4);
        await Assert.That(read.Found![0].Steps).IsEqualTo(2);
        await Assert
            .That(read.Found![0].Preview)
            .IsEquivalentTo([$"2 cups red lentils {tag}", "1 tbsp olive oil", "1 onion, diced"]);
        await Assert.That(read.Skipped!.Single().Name).IsEqualTo("junk");
        var listed = await App.Send<IReadOnlyList<Import>>(new ListImports(sam));
        await Assert.That(listed.Single(i => i.Id == import.Id).FoundCount).IsEqualTo(2);
        await Assert.That(read.Children).IsEmpty();
        await Assert.That(App.Models.GetAsks(ModelAsk.Mentioning(tag))).IsEmpty();
        await Assert.That(App.Blobs.CountHeldBlobs(sam.HouseholdId)).IsEqualTo(1);
    }

    [Test]
    public async Task A_chosen_recipe_is_an_import_to_review_with_everything_read_by_code_and_nothing_is_a_recipe_until_it_is_accepted()
    {
        var sam = await App.CreateHouseholdAsync();
        var tag = ImportScenes.CreateUniqueWord();
        var parent = await ImportFileAsync(
            sam,
            PaprikaFixtures.CreateLibrary(
                CreatePaprikaDish("Lentil Soup", tag),
                CreatePaprikaDish("Pear Tart", tag)
            )
        );

        var child = await ChooseRecipeAsync(sam, parent, 1);

        await Assert.That(child.Status).IsEqualTo(ImportStatus.Drafted);
        await Assert.That(child.ParentId).IsEqualTo(parent.Id);
        var draft = child.Draft!;
        await Assert.That(draft.Method).IsEqualTo(ExtractionSource.PaprikaFile);
        await Assert.That(draft.Title).IsEqualTo($"Pear Tart {tag}");
        var lines = draft.IngredientGroups.Single().Lines;
        await Assert
            .That(lines.Select(l => l.Text))
            .IsEquivalentTo([
                $"2 cups red lentils {tag}",
                "1 tbsp olive oil",
                "1 onion, diced",
                "salt",
            ]);
        await Assert.That(lines[1].Quantity!.Lo).IsEqualTo(new Rational(1));
        await Assert.That(lines[1].Food).IsEqualTo("olive oil");
        await Assert
            .That(draft.StepGroups.Single().Steps)
            .IsEquivalentTo([$"Rinse the lentils {tag}.", "Simmer for 20 minutes."]);
        await Assert
            .That(draft.Notes)
            .IsEquivalentTo([
                "A plain weeknight soup.",
                "Keeps three days in the fridge.",
                "Thickens as it cools.",
                "Source: Aunt Mira",
                "Nutrition: 210 kcal per serving",
            ]);
        await Assert.That(draft.Yield).IsEqualTo("4 servings");
        await Assert.That(draft.PrepTime).IsEqualTo(TimeSpan.FromMinutes(10));
        await Assert.That(draft.CookTime).IsEqualTo(TimeSpan.FromMinutes(65));
        await Assert.That(draft.TotalTime).IsEqualTo(TimeSpan.FromMinutes(75));
        await Assert.That(draft.SuggestedTags).IsEquivalentTo(["Soups", "Weeknight"]);
        await Assert.That(draft.HasAiMarks).IsFalse();
        await Assert
            .That(child.Snapshot!.FinalUrl)
            .IsEqualTo(new Uri("https://example.com/recipes/lentil-soup"));
        var open = await ImportScenes.ReadAsync(App, sam, child.Id);
        await Assert.That(open.Text).StartsWith($"Pear Tart {tag}");
        await Assert.That(await App.CountRecipesAsync(sam)).IsEqualTo(0);
        await Assert.That(App.Models.GetAsks(ModelAsk.Mentioning(tag))).IsEmpty();

        var saved = await App.Send<Result<Recipe>>(CreateReviewedRecipe(sam, child));

        await Assert.That(await App.CountRecipesAsync(sam)).IsEqualTo(1);
        var recipe = (await App.Send<Result<Recipe>>(new GetRecipe(sam, saved.Value.Id))).Value;
        await Assert.That(recipe.Tags).IsEquivalentTo(["Soups", "Weeknight"]);
        await Assert.That(recipe.Provenance!.Method).IsEqualTo(ExtractionSource.PaprikaFile);
        await Assert.That(recipe.Provenance.Kind).IsEqualTo(RecipeSourceKind.File);
        await Assert.That(recipe.Provenance.FileName).IsEqualTo("recipes.paprikarecipes");
        await Assert
            .That(recipe.Provenance.SourceUrl)
            .IsEqualTo(new Uri("https://example.com/recipes/lentil-soup"));
    }

    [Test]
    public async Task A_recipes_photo_goes_through_the_image_pipeline_and_becomes_the_recipes_photo_when_accepted()
    {
        var sam = await App.CreateHouseholdAsync();
        var tag = ImportScenes.CreateUniqueWord();
        var picture = GeneratedPictures.CreatePng(1200, 800);
        var parent = await ImportFileAsync(
            sam,
            PaprikaFixtures.CreateLibrary(
                CreatePaprikaDish("Lentil Soup", tag, PaprikaFixtures.EncodePhotoData(picture)),
                CreatePaprikaDish("Pear Tart", tag)
            )
        );

        var child = await ChooseRecipeAsync(sam, parent, 0);

        var image = child.Image!;
        await Assert.That(image.State).IsEqualTo(ImportImageState.Kept);
        await Assert
            .That((image.Format, image.Width, image.Height))
            .IsEqualTo((ImageFormat.Png, 1200, 800));
        var preview = (await App.Send<Result<Blob>>(new GetImportImage(sam, child.Id))).Value;
        await Assert.That(preview.ContentType).IsEqualTo("image/webp");
        await Assert.That(App.Images.GetScript(picture).Requests.Single().MaxEdge).IsEqualTo(640);
        var original = await App.UsePortAsync<IBlobStore, Blob?>(blobs =>
            blobs.ReadAsync(sam.HouseholdId, image.Original!.Value)
        );
        await Assert.That(original!.Content).IsEquivalentTo(picture);

        var saved = await App.Send<Result<Recipe>>(CreateReviewedRecipe(sam, child));

        await Assert.That(saved.Value.Photo!.State).IsEqualTo(RecipePhotoState.Processing);
        await Assert.That(saved.Value.Photo.Format).IsEqualTo(ImageFormat.Png);
        var none = await ChooseRecipeAsync(sam, parent, 1);
        await Assert.That(none.Image).IsNull();
    }

    [Test]
    public async Task A_photo_that_is_not_a_picture_costs_only_the_photo_and_image_url_is_never_fetched()
    {
        var sam = await App.CreateHouseholdAsync();
        var tag = ImportScenes.CreateUniqueWord();
        var fields = CreatePaprikaDish(
            "Lentil Soup",
            tag,
            PaprikaFixtures.EncodePhotoData("not a jpeg"u8.ToArray())
        );
        var neverFetched = new Uri(App.Pages.CreateUrl("never.jpg").AbsoluteUri);
        fields["image_url"] = neverFetched.AbsoluteUri;
        App.Pages.ServeImage(neverFetched, GeneratedPictures.CreatePng(1200, 800));

        var import = await ImportFileAsync(sam, PaprikaFixtures.CreateLibrary(fields));

        var settled = await WaitUntilImageSettledAsync(sam, import.Id);
        await Assert.That(settled.Status).IsEqualTo(ImportStatus.Drafted);
        await Assert.That(settled.Draft!.Title).IsEqualTo($"Lentil Soup {tag}");
        await Assert.That(settled.Image!.State).IsEqualTo(ImportImageState.Failed);
        await Assert.That(settled.Image.Failure).IsEqualTo(ImportImageFailure.NotAnImage);
        await Assert.That(App.Pages.CountImageRequests(neverFetched)).IsEqualTo(0);
        await Assert.That(App.Pages.CountPageRequests(neverFetched)).IsEqualTo(0);
    }

    [Test]
    public async Task A_file_with_exactly_one_recipe_and_nothing_else_goes_straight_to_a_draft_with_its_photo()
    {
        var sam = await App.CreateHouseholdAsync();
        var tag = ImportScenes.CreateUniqueWord();
        var picture = GeneratedPictures.CreatePng(1200, 800);

        var started = await App.Send<Result<Import>>(
            new StartFileImport(
                sam,
                "one.paprikarecipes",
                PaprikaFixtures.CreateLibrary(
                    CreatePaprikaDish("Lentil Soup", tag, PaprikaFixtures.EncodePhotoData(picture))
                )
            )
        );
        var import = await WaitUntilImageSettledAsync(sam, started.Value.Id);

        await Assert.That(import.Status).IsEqualTo(ImportStatus.Drafted);
        await Assert.That(import.Draft!.Title).IsEqualTo($"Lentil Soup {tag}");
        await Assert.That(import.Image!.State).IsEqualTo(ImportImageState.Kept);
        await Assert.That((await ImportScenes.ReadAsync(App, sam, import.Id)).Found).IsNull();
        await Assert.That(App.Models.GetAsks(ModelAsk.Mentioning(tag))).IsEmpty();
    }

    [Test]
    public async Task A_lone_paprikarecipe_file_goes_straight_to_a_draft_with_its_photo_and_tags()
    {
        var sam = await App.CreateHouseholdAsync();
        var tag = ImportScenes.CreateUniqueWord();
        var picture = GeneratedPictures.CreatePng(1200, 800);
        var lone = PaprikaFixtures
            .CreateZipEntry(
                CreatePaprikaDish("Lentil Soup", tag, PaprikaFixtures.EncodePhotoData(picture))
            )
            .Content;

        var started = await App.Send<Result<Import>>(
            new StartFileImport(sam, "Lentil Soup.paprikarecipe", lone)
        );
        var import = await WaitUntilImageSettledAsync(sam, started.Value.Id);

        await Assert.That(import.Status).IsEqualTo(ImportStatus.Drafted);
        await Assert.That(import.Draft!.Title).IsEqualTo($"Lentil Soup {tag}");
        await Assert.That(import.Draft.Method).IsEqualTo(ExtractionSource.PaprikaFile);
        await Assert.That(import.Image!.State).IsEqualTo(ImportImageState.Kept);
        await Assert.That((await ImportScenes.ReadAsync(App, sam, import.Id)).Found).IsNull();
        await Assert.That(App.Models.GetAsks(ModelAsk.Mentioning(tag))).IsEmpty();
    }

    [Test]
    public async Task A_lone_gzip_that_is_not_a_recipe_is_refused_at_the_start()
    {
        var sam = await App.CreateHouseholdAsync();

        var started = await App.Send<Result<Import>>(
            new StartFileImport(
                sam,
                "notes.paprikarecipe",
                PaprikaFixtures.Gzip("{\"servings\":\"4\"}")
            )
        );

        await Assert.That(started.HasError<ImportFileInvalid>()).IsTrue();
    }

    [Test]
    public async Task A_file_with_one_recipe_and_one_that_is_not_goes_to_a_choice_so_the_skipped_entry_is_seen()
    {
        var sam = await App.CreateHouseholdAsync();
        var tag = ImportScenes.CreateUniqueWord();

        var import = await ImportFileAsync(
            sam,
            PaprikaFixtures.CreateLibraryFromEntries(
                PaprikaFixtures.CreateZipEntry(CreatePaprikaDish("Lentil Soup", tag)),
                ("odd.paprikarecipe", PaprikaFixtures.Gzip("[]"))
            )
        );

        await Assert.That(import.Status).IsEqualTo(ImportStatus.NeedsChoice);
    }

    [Test]
    public async Task Import_it_all_as_one_recipe_does_not_apply_to_a_paprika_file()
    {
        var sam = await App.CreateHouseholdAsync();
        var tag = ImportScenes.CreateUniqueWord();
        var parent = await ImportFileAsync(
            sam,
            PaprikaFixtures.CreateLibrary(
                CreatePaprikaDish("Lentil Soup", tag),
                CreatePaprikaDish("Pear Tart", tag)
            )
        );

        var whole = await App.Send<Result<IReadOnlyList<Import>>>(
            new ChooseRecipes(sam, parent.Id, [], Whole: true)
        );

        await Assert.That(whole.HasError<ImportChoiceInvalid>()).IsTrue();
    }

    [Test]
    public async Task A_file_with_no_recipe_in_it_fails_as_nothing_readable_and_is_kept_to_discard()
    {
        var sam = await App.CreateHouseholdAsync();

        var import = await ImportFileAsync(
            sam,
            PaprikaFixtures.CreateLibraryFromEntries(
                ("a.paprikarecipe", PaprikaFixtures.Gzip("{}"))
            )
        );

        await Assert.That(import.Status).IsEqualTo(ImportStatus.Failed);
        await Assert.That(import.Failure).IsEqualTo(ImportFailure.NothingReadable);
        await Assert.That(App.Blobs.CountHeldBlobs(sam.HouseholdId)).IsEqualTo(1);
    }

    [Test]
    public async Task A_file_that_expands_too_far_or_holds_too_many_recipes_fails_and_harms_nothing_else()
    {
        var sam = await App.CreateHouseholdAsync();
        var gz = PaprikaFixtures.Gzip("{\"name\":\"x\"}");

        var bomb = await ImportFileAsync(
            sam,
            PaprikaFixtures.CreateLibraryFromEntries(
                PaprikaFixtures.CreateBombEntry("bomb", 40L * 1024 * 1024)
            )
        );
        var many = await ImportFileAsync(
            sam,
            PaprikaFixtures.CreateLibraryFromEntries([
                .. Enumerable
                    .Range(0, PaprikaRules.MaxRecipes + 1)
                    .Select(i => ($"r{i}.paprikarecipe", gz)),
            ])
        );

        await Assert.That(bomb.Failure).IsEqualTo(ImportFailure.TooLong);
        await Assert.That(many.Failure).IsEqualTo(ImportFailure.TooManyRecipes);
        await Assert.That(await App.CountRecipesAsync(sam)).IsEqualTo(0);
    }

    [Test]
    public async Task A_zip_that_is_not_a_paprika_file_is_refused_at_the_start_and_nothing_is_stored()
    {
        var sam = await App.CreateHouseholdAsync();

        var plain = await App.Send<Result<Import>>(
            new StartFileImport(sam, "recipes.paprikarecipes", DocumentFixtures.CreatePlainZip())
        );
        var text = await App.Send<Result<Import>>(
            new StartFileImport(sam, "recipes.paprikarecipes", "not a zip"u8.ToArray())
        );

        await Assert.That(plain.HasError<ImportFileInvalid>()).IsTrue();
        await Assert.That(text.HasError<ImportFileInvalid>()).IsTrue();
        await Assert.That(App.Blobs.CountHeldBlobs(sam.HouseholdId)).IsEqualTo(0);
    }

    [Test]
    public async Task A_paprika_file_may_be_larger_than_other_files_up_to_its_own_limit()
    {
        var sam = await App.CreateHouseholdAsync();
        var tag = ImportScenes.CreateUniqueWord();
        var padding = System.Security.Cryptography.RandomNumberGenerator.GetBytes(
            (int)ImportRules.FileMaxBytes + 1024
        );
        var file = PaprikaFixtures.CreateLibraryFromEntries(
            PaprikaFixtures.CreateZipEntry(CreatePaprikaDish("Lentil Soup", tag)),
            ("padding.bin", padding)
        );
        var over = new byte[PaprikaRules.FileMaxBytes + 1];
        over[0] = (byte)'P';

        var allowed = await App.Send<Result<Import>>(
            new StartFileImport(sam, "big.paprikarecipes", file)
        );
        var refused = await App.Send<Result<Import>>(
            new StartFileImport(sam, "huge.paprikarecipes", over)
        );

        await Assert.That(allowed.IsSuccess).IsTrue();
        await Assert.That(refused.HasError<ImportFileTooLarge>()).IsTrue();
    }
}
