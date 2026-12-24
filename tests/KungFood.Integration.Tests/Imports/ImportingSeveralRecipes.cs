using System.Text;
using FluentResults;
using KungFood.Application.Imports;
using KungFood.Application.Recipes;
using KungFood.Domain.Blobs;
using KungFood.Domain.Households;
using KungFood.Domain.Imports;
using KungFood.Domain.Recipes;
using KungFood.Integration.Tests.UseCases;
using KungFood.Repositories;
using KungFood.Testing;

namespace KungFood.Integration.Tests.Imports;

public class ImportingSeveralRecipes
{
    [ClassDataSource<UseCaseSystem>(Shared = SharedType.PerTestSession)]
    public required UseCaseSystem App { get; init; }

    private static readonly string[] Dishes =
    [
        "Lentil Soup",
        "Pear Tart",
        "Mushroom Risotto",
        "Beet Salad",
        "Oat Pancakes",
    ];

    private const string CakeWithFrosting =
        "Carrot Cake\nIngredients\n2 cups flour\n3 carrots\n1 tsp cinnamon\nMethod\n1. Bake the cake.\nFrosting\nIngredients\n1 cup cream cheese\n2 cups icing sugar\nMethod\n1. Beat and spread.";

    private static string CreateDishName(int index, string tag) =>
        index < Dishes.Length ? $"{Dishes[index]} {tag}" : $"Dish Number {index + 1} {tag}";

    private static string CreateRecipeText(string title) =>
        $"{title}\nIngredients\n2 cups {title.ToLowerInvariant()} base\n1 tbsp salt\n3 cloves garlic\n4 eggs\nMethod\n1. Mix everything together.\n2. Cook until done.";

    private static string CreateCookbookText(int count, string tag) =>
        string.Join(
            "\n",
            Enumerable.Range(0, count).Select(i => CreateRecipeText(CreateDishName(i, tag)))
        );

    private static byte[] CreatePdf(string text) =>
        DocumentFixtures.CreatePdf([.. text.Split('\n').Chunk(35).Select(page => page.ToArray())]);

    private async Task<Import> ImportFileAsync(Caller who, string name, string text)
    {
        var started = await App.Send<Result<Import>>(
            new StartFileImport(who, $"{name}.pdf", CreatePdf(text))
        );
        return await ImportScenes.WaitUntilSettledAsync(App, who, started.Value.Id);
    }

    private async Task<Import> ImportTextAsync(Caller who, string text)
    {
        var started = await App.Send<Result<Import>>(new StartImport(who, null, text));
        return await ImportScenes.WaitUntilSettledAsync(App, who, started.Value.Id);
    }

    private async Task<Import> ImportBrokenPdfAsync(Caller who)
    {
        var started = await App.Send<Result<Import>>(
            new StartFileImport(who, "broken.pdf", DocumentFixtures.CreateCorruptPdf())
        );
        return await ImportScenes.WaitUntilSettledAsync(App, who, started.Value.Id);
    }

    private async Task<IReadOnlyList<Import>> ChooseRecipeAsync(
        Caller who,
        Guid parent,
        params int[] indexes
    )
    {
        var chosen = await App.Send<Result<IReadOnlyList<Import>>>(
            new ChooseRecipes(who, parent, indexes)
        );
        await Assert.That(chosen.IsSuccess).IsTrue();
        return chosen.Value;
    }

    private Task<Import> WaitUntilSettledAsync(Caller who, Import import) =>
        ImportScenes.WaitUntilSettledAsync(App, who, import.Id);

    private Task<IReadOnlyList<Import>> ListImportsAsync(Caller who) =>
        App.Send<IReadOnlyList<Import>>(new ListImports(who));

    private static CreateRecipe CreateReviewedRecipe(Caller sam, Guid importId, string title) =>
        new(
            sam,
            title,
            [
                new IngredientGroupInput(
                    null,
                    [new IngredientLineInput("1 tbsp salt", 1, 1, "tbsp", "salt", null)]
                ),
            ],
            [new StepGroupInput(null, [new("Mix everything together.")])],
            importId
        );

    private Task<bool> WaitForBlobCountAsync(Caller who, int expected) =>
        Eventually.Is(() => Task.FromResult(App.Blobs.CountHeldBlobs(who.HouseholdId) == expected));

    [Test]
    public async Task A_file_with_several_recipes_waits_for_a_choice_and_lists_what_was_found()
    {
        var sam = await App.CreateHouseholdAsync();
        var tag = ImportScenes.CreateUniqueWord();

        var import = await ImportFileAsync(sam, "cookbook", CreateCookbookText(3, tag));

        await Assert.That(import.Status).IsEqualTo(ImportStatus.NeedsChoice);
        await Assert.That(import.Draft).IsNull();
        var read = await ImportScenes.ReadAsync(App, sam, import.Id);
        await Assert
            .That(read.Found!.Select(f => f.Title))
            .IsEquivalentTo(Enumerable.Range(0, 3).Select(i => CreateDishName(i, tag)));
        await Assert.That(read.Found![0].IngredientLines).IsEqualTo(4);
        await Assert.That(read.Found![0].Steps).IsEqualTo(2);
        await Assert
            .That(read.Found![0].Preview)
            .IsEquivalentTo([$"2 cups lentil soup {tag} base", "1 tbsp salt", "3 cloves garlic"]);
        await Assert.That(read.Text).IsNull();
        await Assert.That(read.Children).IsEmpty();
        await Assert.That(App.Models.GetAsks(ModelAsk.Mentioning(tag))).IsEmpty();
        await Assert.That(App.Blobs.CountHeldBlobs(sam.HouseholdId)).IsEqualTo(1);
    }

    private async Task<Import> FindListedAsync(Caller who, Guid importId) =>
        (await ListImportsAsync(who)).Single(i => i.Id == importId);

    [Test]
    [Arguments(false)]
    [Arguments(true)]
    public async Task The_queue_says_how_many_recipes_were_found_and_how_many_are_left(bool pasted)
    {
        var sam = await App.CreateHouseholdAsync();
        var text = CreateCookbookText(3, ImportScenes.CreateUniqueWord());

        var parent = pasted
            ? await ImportTextAsync(sam, text)
            : await ImportFileAsync(sam, "cookbook", text);
        var before = await FindListedAsync(sam, parent.Id);
        var chosen = await ChooseRecipeAsync(sam, parent.Id, 1);
        await WaitUntilSettledAsync(sam, chosen[0]);
        var after = await FindListedAsync(sam, parent.Id);
        await App.Send<Result>(new DiscardImport(sam, chosen[0].Id));
        var discarded = await FindListedAsync(sam, parent.Id);

        await Assert.That((before.FoundCount, before.RecipesLeft)).IsEqualTo((3, 3));
        await Assert.That((after.FoundCount, after.RecipesLeft)).IsEqualTo((3, 2));
        await Assert.That(discarded.RecipesLeft).IsEqualTo(3);
    }

    [Test]
    public async Task Taking_it_all_as_one_recipe_chooses_none_of_those_found()
    {
        var sam = await App.CreateHouseholdAsync();
        var parent = await ImportFileAsync(
            sam,
            "cookbook",
            CreateCookbookText(2, ImportScenes.CreateUniqueWord())
        );

        await App.Send<Result<IReadOnlyList<Import>>>(new ChooseRecipes(sam, parent.Id, [], true));

        await Assert.That((await FindListedAsync(sam, parent.Id)).RecipesLeft).IsEqualTo(2);
    }

    [Test]
    public async Task A_file_with_one_recipe_goes_straight_to_a_draft_as_before()
    {
        var sam = await App.CreateHouseholdAsync();
        var title = CreateDishName(0, ImportScenes.CreateUniqueWord());

        var import = await ImportFileAsync(sam, "single", CreateRecipeText(title));

        await Assert.That(import.Status).IsEqualTo(ImportStatus.Drafted);
        await Assert.That(import.Draft!.Title).IsEqualTo(title);
        await Assert.That((await ImportScenes.ReadAsync(App, sam, import.Id)).Found).IsNull();
    }

    [Test]
    public async Task Pasted_text_with_several_recipes_waits_for_a_choice_at_once()
    {
        var sam = await App.CreateHouseholdAsync();

        var started = await App.Send<Result<Import>>(
            new StartImport(sam, null, CreateCookbookText(2, ImportScenes.CreateUniqueWord()))
        );

        await Assert.That(started.Value.Status).IsEqualTo(ImportStatus.NeedsChoice);
        var read = await ImportScenes.ReadAsync(App, sam, started.Value.Id);
        await Assert.That(read.Found!.Count).IsEqualTo(2);
        await Assert.That(App.Blobs.CountHeldBlobs(sam.HouseholdId)).IsEqualTo(1);
    }

    [Test]
    [Arguments(false)]
    [Arguments(true)]
    public async Task More_than_fifty_recipes_fail_the_import_with_a_reason_and_fifty_are_offered(
        bool pasted
    )
    {
        var sam = await App.CreateHouseholdAsync();
        var tag = ImportScenes.CreateUniqueWord();

        var offered = pasted
            ? await ImportTextAsync(sam, CreateCookbookText(ImportRules.MaxFoundRecipes, tag))
            : await ImportFileAsync(
                sam,
                "fifty",
                CreateCookbookText(ImportRules.MaxFoundRecipes, tag)
            );
        var refused = pasted
            ? await ImportTextAsync(sam, CreateCookbookText(ImportRules.MaxFoundRecipes + 1, tag))
            : await ImportFileAsync(
                sam,
                "fifty-one",
                CreateCookbookText(ImportRules.MaxFoundRecipes + 1, tag)
            );

        await Assert.That(offered.Status).IsEqualTo(ImportStatus.NeedsChoice);
        await Assert.That(refused.Status).IsEqualTo(ImportStatus.Failed);
        await Assert.That(refused.Failure).IsEqualTo(ImportFailure.TooManyRecipes);
        await Assert.That(refused.Snapshot).IsNotNull();
        await Assert.That(App.Blobs.CountHeldBlobs(sam.HouseholdId)).IsEqualTo(2);
    }

    [Test]
    public async Task Choosing_makes_an_import_for_each_with_its_own_text_and_each_is_drafted()
    {
        var sam = await App.CreateHouseholdAsync();
        var tag = ImportScenes.CreateUniqueWord();
        var parent = await ImportFileAsync(sam, "cookbook", CreateCookbookText(4, tag));

        var chosen = await ChooseRecipeAsync(sam, parent.Id, 2, 0);

        await Assert.That(chosen.Select(c => c.PartIndex!.Value)).IsEquivalentTo([2, 0]);
        await Assert.That(chosen.All(c => c.ParentId == parent.Id)).IsTrue();
        await Assert.That(chosen.All(c => c.Kind == ImportSourceKind.File)).IsTrue();
        await Assert.That(chosen.All(c => c.FileName == "cookbook.pdf")).IsTrue();
        await Assert.That(chosen.Select(c => c.Id).Distinct().Count()).IsEqualTo(2);
        await Assert.That(App.Blobs.CountHeldBlobs(sam.HouseholdId)).IsEqualTo(3);

        foreach (var child in chosen)
        {
            var settled = await WaitUntilSettledAsync(sam, child);
            var own = await App.UsePortAsync<IBlobStore, Blob?>(blobs =>
                blobs.ReadAsync(sam.HouseholdId, settled.Snapshot!.Blob)
            );
            await Assert.That(settled.Status).IsEqualTo(ImportStatus.Drafted);
            await Assert.That(settled.Snapshot!.ContentType).IsEqualTo("text/plain");
            await Assert.That(settled.Snapshot.Blob).IsNotEqualTo(parent.Snapshot!.Blob);
            await Assert
                .That(Encoding.UTF8.GetString(own!.Content))
                .IsEqualTo(CreateRecipeText(CreateDishName(child.PartIndex!.Value, tag)));
            await Assert
                .That(settled.Draft!.Title)
                .IsEqualTo(CreateDishName(child.PartIndex.Value, tag));
            await Assert.That(settled.Draft.Method).IsEqualTo(ExtractionSource.DocumentText);
        }
        await Assert.That(App.Models.GetAsks(ModelAsk.Mentioning(tag))).IsEmpty();
        await Assert
            .That((await ImportScenes.ReadAsync(App, sam, parent.Id)).Status)
            .IsEqualTo(ImportStatus.NeedsChoice);
    }

    [Test]
    public async Task A_chosen_recipe_is_reviewed_and_saved_like_any_import_and_records_the_file()
    {
        var sam = await App.CreateHouseholdAsync();
        var parent = await ImportFileAsync(
            sam,
            "cookbook",
            CreateCookbookText(3, ImportScenes.CreateUniqueWord())
        );
        var child = await WaitUntilSettledAsync(
            sam,
            (await ChooseRecipeAsync(sam, parent.Id, 1))[0]
        );

        var saved = await App.Send<Result<Recipe>>(
            CreateReviewedRecipe(sam, child.Id, "Pear Tart")
        );

        var provenance = (await App.Send<Result<Recipe>>(new GetRecipe(sam, saved.Value.Id)))
            .Value
            .Provenance!;
        await Assert.That(provenance.Kind).IsEqualTo(RecipeSourceKind.File);
        await Assert.That(provenance.FileName).IsEqualTo("cookbook.pdf");
        await Assert.That(provenance.ImportId).IsEqualTo(child.Id);
        await Assert
            .That((await ImportScenes.ReadAsync(App, sam, child.Id)).Status)
            .IsEqualTo(ImportStatus.Saved);

        await App.Send<Result>(new DeleteRecipe(sam, saved.Value.Id));

        await Assert.That(await WaitForBlobCountAsync(sam, 1)).IsTrue();
    }

    [Test]
    public async Task Recipes_chosen_from_pasted_text_are_pasted_text_imports()
    {
        var sam = await App.CreateHouseholdAsync();
        var tag = ImportScenes.CreateUniqueWord();
        var parent = await ImportTextAsync(sam, CreateCookbookText(2, tag));

        var child = await WaitUntilSettledAsync(
            sam,
            (await ChooseRecipeAsync(sam, parent.Id, 0))[0]
        );
        var text = (await ImportScenes.ReadAsync(App, sam, child.Id)).Text;
        var saved = await App.Send<Result<Recipe>>(
            CreateReviewedRecipe(sam, child.Id, CreateDishName(0, tag))
        );

        await Assert.That(child.Kind).IsEqualTo(ImportSourceKind.Text);
        await Assert.That(child.FileName).IsNull();
        await Assert.That(child.Status).IsEqualTo(ImportStatus.Drafted);
        await Assert.That(text).IsEqualTo(CreateRecipeText(CreateDishName(0, tag)));
        var provenance = (await App.Send<Result<Recipe>>(new GetRecipe(sam, saved.Value.Id)))
            .Value
            .Provenance!;
        await Assert.That(provenance.Kind).IsEqualTo(RecipeSourceKind.Text);
    }

    [Test]
    public async Task The_waiting_import_lists_the_recipes_chosen_so_far_and_more_can_be_chosen_later()
    {
        var sam = await App.CreateHouseholdAsync();
        var parent = await ImportFileAsync(
            sam,
            "cookbook",
            CreateCookbookText(4, ImportScenes.CreateUniqueWord())
        );
        await ChooseRecipeAsync(sam, parent.Id, 3);
        await ChooseRecipeAsync(sam, parent.Id, 1);

        var read = await ImportScenes.ReadAsync(App, sam, parent.Id);

        await Assert.That(read.Children!.Select(c => c.PartIndex!.Value)).IsEquivalentTo([1, 3]);
        await Assert.That(read.Found!.Count).IsEqualTo(4);
    }

    [Test]
    public async Task Choosing_a_recipe_again_answers_the_import_already_made_and_makes_no_second()
    {
        var sam = await App.CreateHouseholdAsync();
        var parent = await ImportFileAsync(
            sam,
            "cookbook",
            CreateCookbookText(3, ImportScenes.CreateUniqueWord())
        );
        var first = await ChooseRecipeAsync(sam, parent.Id, 1);

        var again = await ChooseRecipeAsync(sam, parent.Id, 1, 2);

        await Assert.That(again[0].Id).IsEqualTo(first[0].Id);
        await Assert.That(again[1].PartIndex).IsEqualTo(2);
        await Assert
            .That((await ImportScenes.ReadAsync(App, sam, parent.Id)).Children!.Count)
            .IsEqualTo(2);
        await Assert.That(App.Blobs.CountHeldBlobs(sam.HouseholdId)).IsEqualTo(3);
    }

    [Test]
    public async Task A_recipe_whose_import_was_discarded_can_be_chosen_again_as_a_new_import()
    {
        var sam = await App.CreateHouseholdAsync();
        var parent = await ImportFileAsync(
            sam,
            "cookbook",
            CreateCookbookText(3, ImportScenes.CreateUniqueWord())
        );
        var first = await WaitUntilSettledAsync(
            sam,
            (await ChooseRecipeAsync(sam, parent.Id, 0))[0]
        );
        await App.Send<Result>(new DiscardImport(sam, first.Id));

        var again = await ChooseRecipeAsync(sam, parent.Id, 0);

        await Assert.That(again[0].Id).IsNotEqualTo(first.Id);
        await Assert
            .That((await ImportScenes.ReadAsync(App, sam, parent.Id)).Children!.Select(c => c.Id))
            .IsEquivalentTo([again[0].Id]);
    }

    [Test]
    public async Task A_choice_that_is_empty_repeats_an_index_or_names_one_not_found_is_refused_and_nothing_is_made()
    {
        var sam = await App.CreateHouseholdAsync();
        var parent = await ImportFileAsync(
            sam,
            "cookbook",
            CreateCookbookText(3, ImportScenes.CreateUniqueWord())
        );
        var blobs = App.Blobs.CountHeldBlobs(sam.HouseholdId);

        foreach (var indexes in new[] { Array.Empty<int>(), [1, 1], [3], [-1], [0, 7] })
        {
            var refused = await App.Send<Result<IReadOnlyList<Import>>>(
                new ChooseRecipes(sam, parent.Id, indexes)
            );
            await Assert.That(refused.HasError<ImportChoiceInvalid>()).IsTrue();
        }

        await Assert.That((await ListImportsAsync(sam)).Count).IsEqualTo(1);
        await Assert.That(App.Blobs.CountHeldBlobs(sam.HouseholdId)).IsEqualTo(blobs);
    }

    [Test]
    public async Task Choosing_from_an_import_that_is_not_waiting_or_is_unknown_is_refused()
    {
        var sam = await App.CreateHouseholdAsync();
        var single = await ImportFileAsync(
            sam,
            "single",
            CreateRecipeText(CreateDishName(0, ImportScenes.CreateUniqueWord()))
        );

        var notWaiting = await App.Send<Result<IReadOnlyList<Import>>>(
            new ChooseRecipes(sam, single.Id, [0])
        );
        var unknown = await App.Send<Result<IReadOnlyList<Import>>>(
            new ChooseRecipes(sam, Guid.NewGuid(), [0])
        );

        await Assert.That(notWaiting.HasError<ImportHasNoChoice>()).IsTrue();
        await Assert.That(unknown.HasError<NoSuchImport>()).IsTrue();
    }

    [Test]
    public async Task The_queue_lists_unfinished_imports_newest_first_and_leaves_out_finished_ones()
    {
        var sam = await App.CreateHouseholdAsync();
        var tag = ImportScenes.CreateUniqueWord();
        var drafted = await ImportTextAsync(sam, CreateRecipeText(CreateDishName(0, tag)));
        App.Clock.Advance(TimeSpan.FromMinutes(1));
        var saved = await ImportTextAsync(sam, CreateRecipeText(CreateDishName(1, tag)));
        await App.Send<Result<Recipe>>(CreateReviewedRecipe(sam, saved.Id, "Pear Tart"));
        App.Clock.Advance(TimeSpan.FromMinutes(1));
        var discarded = await ImportTextAsync(sam, CreateRecipeText(CreateDishName(3, tag)));
        await App.Send<Result>(new DiscardImport(sam, discarded.Id));
        App.Clock.Advance(TimeSpan.FromMinutes(1));
        var failed = await ImportBrokenPdfAsync(sam);
        App.Clock.Advance(TimeSpan.FromMinutes(1));
        var waiting = await ImportFileAsync(sam, "cookbook", CreateCookbookText(3, tag));
        App.Clock.Advance(TimeSpan.FromMinutes(1));
        var child = await WaitUntilSettledAsync(
            sam,
            (await ChooseRecipeAsync(sam, waiting.Id, 2))[0]
        );
        var deletedRecipe = await ImportTextAsync(sam, CreateRecipeText(CreateDishName(4, tag)));
        var deleted = await App.Send<Result<Recipe>>(
            CreateReviewedRecipe(sam, deletedRecipe.Id, "Oat Pancakes")
        );
        await App.Send<Result>(new DeleteRecipe(sam, deleted.Value.Id));

        var queue = await ListImportsAsync(sam);

        await Assert
            .That(
                queue.Select(i => i.Id).SequenceEqual([child.Id, waiting.Id, failed.Id, drafted.Id])
            )
            .IsTrue();
        await Assert
            .That(
                queue
                    .Select(i => i.Status)
                    .SequenceEqual([
                        ImportStatus.Drafted,
                        ImportStatus.NeedsChoice,
                        ImportStatus.Failed,
                        ImportStatus.Drafted,
                    ])
            )
            .IsTrue();
        await Assert
            .That(
                queue
                    .Select(i => i.DisplayName)
                    .SequenceEqual([
                        CreateDishName(2, tag),
                        "cookbook.pdf",
                        "broken.pdf",
                        CreateDishName(0, tag),
                    ])
            )
            .IsTrue();
        await Assert.That(queue[0].ParentId).IsEqualTo(waiting.Id);
        await Assert.That(queue[1].ParentId).IsNull();
    }

    [Test]
    public async Task Discarding_a_waiting_import_removes_its_file_and_it_leaves_the_queue_but_its_chosen_recipes_stay()
    {
        var sam = await App.CreateHouseholdAsync();
        var parent = await ImportFileAsync(
            sam,
            "cookbook",
            CreateCookbookText(3, ImportScenes.CreateUniqueWord())
        );
        var child = await WaitUntilSettledAsync(
            sam,
            (await ChooseRecipeAsync(sam, parent.Id, 0))[0]
        );
        await Assert.That(App.Blobs.CountHeldBlobs(sam.HouseholdId)).IsEqualTo(2);

        var discarded = await App.Send<Result>(new DiscardImport(sam, parent.Id));

        await Assert.That(discarded.IsSuccess).IsTrue();
        await Assert.That(App.Blobs.CountHeldBlobs(sam.HouseholdId)).IsEqualTo(1);
        var read = await ImportScenes.ReadAsync(App, sam, parent.Id);
        await Assert.That(read.Status).IsEqualTo(ImportStatus.Discarded);
        await Assert.That(read.Snapshot).IsNull();
        await Assert
            .That((await ListImportsAsync(sam)).Select(i => i.Id))
            .IsEquivalentTo([child.Id]);
        await Assert
            .That((await ImportScenes.ReadAsync(App, sam, child.Id)).Status)
            .IsEqualTo(ImportStatus.Drafted);
        var choose = await App.Send<Result<IReadOnlyList<Import>>>(
            new ChooseRecipes(sam, parent.Id, [1])
        );
        await Assert.That(choose.HasError<ImportHasNoChoice>()).IsTrue();
    }

    [Test]
    public async Task A_drafted_and_a_failed_import_can_be_discarded_and_their_stored_text_goes()
    {
        var sam = await App.CreateHouseholdAsync();
        var drafted = await ImportTextAsync(
            sam,
            CreateRecipeText(CreateDishName(0, ImportScenes.CreateUniqueWord()))
        );
        var failed = await ImportBrokenPdfAsync(sam);
        await Assert.That(App.Blobs.CountHeldBlobs(sam.HouseholdId)).IsEqualTo(2);

        await App.Send<Result>(new DiscardImport(sam, drafted.Id));
        await App.Send<Result>(new DiscardImport(sam, failed.Id));

        await Assert.That(App.Blobs.CountHeldBlobs(sam.HouseholdId)).IsEqualTo(0);
        await Assert.That(await ListImportsAsync(sam)).IsEmpty();
    }

    [Test]
    public async Task A_saved_import_cannot_be_discarded_and_keeps_its_file()
    {
        var sam = await App.CreateHouseholdAsync();
        var title = CreateDishName(0, ImportScenes.CreateUniqueWord());
        var import = await ImportTextAsync(sam, CreateRecipeText(title));
        await App.Send<Result<Recipe>>(CreateReviewedRecipe(sam, import.Id, title));

        var refused = await App.Send<Result>(new DiscardImport(sam, import.Id));

        await Assert.That(refused.HasError<ImportAlreadySaved>()).IsTrue();
        await Assert.That(App.Blobs.CountHeldBlobs(sam.HouseholdId)).IsEqualTo(1);
        await Assert
            .That((await ImportScenes.ReadAsync(App, sam, import.Id)).Status)
            .IsEqualTo(ImportStatus.Saved);
    }

    [Test]
    public async Task An_import_discarded_twice_or_unknown_is_refused()
    {
        var sam = await App.CreateHouseholdAsync();
        var import = await ImportTextAsync(
            sam,
            CreateRecipeText(CreateDishName(0, ImportScenes.CreateUniqueWord()))
        );
        await App.Send<Result>(new DiscardImport(sam, import.Id));

        var twice = await App.Send<Result>(new DiscardImport(sam, import.Id));
        var unknown = await App.Send<Result>(new DiscardImport(sam, Guid.NewGuid()));

        await Assert.That(twice.HasError<ImportNotDiscardable>()).IsTrue();
        await Assert.That(unknown.HasError<NoSuchImport>()).IsTrue();
    }

    [Test]
    public async Task A_blob_store_that_fails_to_remove_the_file_does_not_stop_the_discard()
    {
        var sam = await App.CreateHouseholdAsync();
        App.Blobs.RefuseRemovals(sam.HouseholdId);
        var parent = await ImportFileAsync(
            sam,
            "cookbook",
            CreateCookbookText(2, ImportScenes.CreateUniqueWord())
        );

        var discarded = await App.Send<Result>(new DiscardImport(sam, parent.Id));

        await Assert.That(discarded.IsSuccess).IsTrue();
        await Assert
            .That((await ImportScenes.ReadAsync(App, sam, parent.Id)).Status)
            .IsEqualTo(ImportStatus.Discarded);
        await Assert.That(await ListImportsAsync(sam)).IsEmpty();
    }

    [Test]
    public async Task Another_household_cannot_see_choose_from_or_discard_the_import_nor_see_it_queued()
    {
        var (sam, alex) = await App.CreateTwoHouseholdsAsync();
        var parent = await ImportFileAsync(
            sam,
            "cookbook",
            CreateCookbookText(3, ImportScenes.CreateUniqueWord())
        );
        var child = (await ChooseRecipeAsync(sam, parent.Id, 0))[0];
        var blobs = App.Blobs.CountHeldBlobs(sam.HouseholdId);

        var reads = await App.Send<Result<Import>>(new GetImport(alex, parent.Id));
        var chooses = await App.Send<Result<IReadOnlyList<Import>>>(
            new ChooseRecipes(alex, parent.Id, [1])
        );
        var discards = await App.Send<Result>(new DiscardImport(alex, parent.Id));
        var discardsChild = await App.Send<Result>(new DiscardImport(alex, child.Id));

        await Assert.That(reads.HasError<NoSuchImport>()).IsTrue();
        await Assert.That(chooses.HasError<NoSuchImport>()).IsTrue();
        await Assert.That(discards.HasError<NoSuchImport>()).IsTrue();
        await Assert.That(discardsChild.HasError<NoSuchImport>()).IsTrue();
        await Assert.That(await ListImportsAsync(alex)).IsEmpty();
        await Assert.That((await ListImportsAsync(sam)).Count).IsEqualTo(2);
        await Assert.That(App.Blobs.CountHeldBlobs(sam.HouseholdId)).IsEqualTo(blobs);
        await Assert
            .That((await ImportScenes.ReadAsync(App, sam, parent.Id)).Status)
            .IsEqualTo(ImportStatus.NeedsChoice);
    }

    [Test]
    public async Task Importing_it_all_as_one_recipe_makes_one_child_read_as_the_whole_text_always_was()
    {
        var sam = await App.CreateHouseholdAsync();
        var parent = await ImportFileAsync(sam, "cake", CakeWithFrosting);
        await Assert.That(parent.Status).IsEqualTo(ImportStatus.NeedsChoice);

        var whole = await App.Send<Result<IReadOnlyList<Import>>>(
            new ChooseRecipes(sam, parent.Id, [], Whole: true)
        );
        var child = await WaitUntilSettledAsync(sam, whole.Value.Single());
        var plain = PastedTextReader.Read(CakeWithFrosting)!;

        await Assert.That(child.Status).IsEqualTo(ImportStatus.Drafted);
        await Assert.That(child.PartIndex).IsEqualTo(-1);
        await Assert.That(child.PartTitle).IsEqualTo("cake.pdf, as one recipe");
        await Assert.That(child.ParentId).IsEqualTo(parent.Id);
        await Assert.That(child.Draft!.Title).IsEqualTo(plain.Title);
        await Assert
            .That(child.Draft.IngredientGroups.Sum(g => g.Lines.Count))
            .IsEqualTo(plain.Ingredients.Count);
        await Assert
            .That((await ImportScenes.ReadAsync(App, sam, child.Id)).Text)
            .IsEqualTo(CakeWithFrosting);
    }

    [Test]
    public async Task Importing_it_all_again_answers_the_same_child_and_can_sit_beside_recipes_chosen_by_place()
    {
        var sam = await App.CreateHouseholdAsync();
        var parent = await ImportFileAsync(sam, "cake", CakeWithFrosting);
        var first = await App.Send<Result<IReadOnlyList<Import>>>(
            new ChooseRecipes(sam, parent.Id, [], Whole: true)
        );

        var again = await App.Send<Result<IReadOnlyList<Import>>>(
            new ChooseRecipes(sam, parent.Id, [], Whole: true)
        );
        var byPlace = await ChooseRecipeAsync(sam, parent.Id, 1);

        await Assert.That(again.Value.Single().Id).IsEqualTo(first.Value.Single().Id);
        await Assert.That(byPlace[0].PartIndex).IsEqualTo(1);
        var read = await ImportScenes.ReadAsync(App, sam, parent.Id);
        await Assert.That(read.Children!.Count).IsEqualTo(2);
        await Assert.That(read.Children!.Select(c => c.PartIndex)).Contains(-1);
    }

    [Test]
    public async Task Importing_it_all_together_with_places_is_refused_and_nothing_is_made()
    {
        var sam = await App.CreateHouseholdAsync();
        var parent = await ImportFileAsync(sam, "cake", CakeWithFrosting);

        var both = await App.Send<Result<IReadOnlyList<Import>>>(
            new ChooseRecipes(sam, parent.Id, [0], Whole: true)
        );
        var neither = await App.Send<Result<IReadOnlyList<Import>>>(
            new ChooseRecipes(sam, parent.Id, [], Whole: false)
        );

        await Assert.That(both.HasError<ImportChoiceInvalid>()).IsTrue();
        await Assert.That(neither.HasError<ImportChoiceInvalid>()).IsTrue();
        await Assert.That((await ImportScenes.ReadAsync(App, sam, parent.Id)).Children).IsEmpty();
    }

    [Test]
    public async Task Another_household_cannot_import_the_document_as_one_recipe()
    {
        var (sam, alex) = await App.CreateTwoHouseholdsAsync();
        var parent = await ImportFileAsync(sam, "cake", CakeWithFrosting);

        var refused = await App.Send<Result<IReadOnlyList<Import>>>(
            new ChooseRecipes(alex, parent.Id, [], Whole: true)
        );

        await Assert.That(refused.HasError<NoSuchImport>()).IsTrue();
        await Assert.That((await ListImportsAsync(sam)).Count).IsEqualTo(1);
    }
}
