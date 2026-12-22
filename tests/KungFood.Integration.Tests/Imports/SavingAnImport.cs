using FluentResults;
using KungFood.Application.Imports;
using KungFood.Application.Recipes;
using KungFood.Domain.Households;
using KungFood.Domain.Imports;
using KungFood.Domain.Recipes;
using KungFood.Integration.Tests.UseCases;
using KungFood.Kitchen;
using KungFood.Repositories;

namespace KungFood.Integration.Tests.Imports;

public class SavingAnImport
{
    [ClassDataSource<UseCaseSystem>(Shared = SharedType.PerTestSession)]
    public required UseCaseSystem App { get; init; }

    private async Task<(Caller Sam, Import Import)> DraftImportAsync(Uri? finalUrl = null)
    {
        var sam = await App.CreateHouseholdAsync();
        var url = App.Pages.CreateUrl();
        App.Pages.Serve(
            url,
            new FetchedPage(
                System.Text.Encoding.UTF8.GetBytes(ImportScenes.CreatePancakesHtml()),
                finalUrl ?? url,
                "text/html"
            )
        );
        var started = await ImportScenes.StartImportAsync(App, sam, url);
        return (sam, await ImportScenes.WaitUntilSettledAsync(App, sam, started.Id));
    }

    private static CreateRecipe CreateReviewedRecipe(
        Caller sam,
        Guid? importId,
        string title = "Pancakes"
    ) =>
        new(
            sam,
            title,
            [
                new IngredientGroupInput(
                    null,
                    [new IngredientLineInput("2 eggs, beaten", 2, 1, null, "eggs", "beaten")]
                ),
            ],
            [new StepGroupInput(null, [new("Whisk.")])],
            importId
        );

    private async Task<int> CountRecipesAsync(Caller who) =>
        (await App.Send<Result<IReadOnlyList<RecipeListing>>>(new ListRecipes(who))).Value.Count;

    [Test]
    public async Task Saving_a_drafted_import_makes_a_recipe_from_what_the_member_sent_not_from_the_stored_draft()
    {
        var (sam, import) = await DraftImportAsync();

        var saved = await App.Send<Result<Recipe>>(
            CreateReviewedRecipe(sam, import.Id, "My pancakes")
        );

        await Assert.That(saved.IsSuccess).IsTrue();
        var recipe = (await App.Send<Result<Recipe>>(new GetRecipe(sam, saved.Value.Id))).Value;
        await Assert.That(recipe.Title).IsEqualTo("My pancakes");
        await Assert
            .That(recipe.IngredientGroups.Single().Lines.Select(l => l.Text))
            .IsEquivalentTo(["2 eggs, beaten"]);
        await Assert
            .That(recipe.StepGroups.Single().Steps.Select(s => s.Text))
            .IsEquivalentTo(["Whisk."]);
    }

    [Test]
    public async Task The_yield_times_and_notes_the_member_reviewed_are_saved_onto_the_recipe()
    {
        var (sam, import) = await DraftImportAsync();

        var saved = await App.Send<Result<Recipe>>(
            CreateReviewedRecipe(sam, import.Id) with
            {
                Facts = new RecipeFactsInput(
                    new YieldInput(6, 1, null, null, "servings"),
                    10,
                    30,
                    null,
                    ["Serve warm."]
                ),
            }
        );

        var recipe = (await App.Send<Result<Recipe>>(new GetRecipe(sam, saved.Value.Id))).Value;
        await Assert
            .That(recipe.Yield)
            .IsEqualTo(new RecipeYield(new Rational(6), null, "servings"));
        await Assert.That(recipe.PrepMinutes).IsEqualTo(10);
        await Assert.That(recipe.CookMinutes).IsEqualTo(30);
        await Assert.That(recipe.TotalMinutes).IsNull();
        await Assert.That(recipe.Notes).IsEquivalentTo(["Serve warm."]);
    }

    [Test]
    public async Task An_import_saved_without_them_makes_a_recipe_without_them()
    {
        var (sam, import) = await DraftImportAsync();

        var saved = await App.Send<Result<Recipe>>(CreateReviewedRecipe(sam, import.Id));

        await Assert.That(saved.Value.Yield).IsNull();
        await Assert.That(saved.Value.PrepMinutes).IsNull();
        await Assert.That(saved.Value.Notes).IsEmpty();
    }

    [Test]
    public async Task The_recipe_carries_provenance_stamped_from_the_import_its_final_address_method_snapshot_time_and_the_parser_version()
    {
        var final = new Uri($"https://www.recipes.example/{Guid.NewGuid():N}/pancakes-final");
        var (sam, import) = await DraftImportAsync(final);

        var saved = await App.Send<Result<Recipe>>(CreateReviewedRecipe(sam, import.Id));

        var provenance = (await App.Send<Result<Recipe>>(new GetRecipe(sam, saved.Value.Id)))
            .Value
            .Provenance!;
        await Assert.That(provenance.SourceUrl).IsEqualTo(final);
        await Assert.That(provenance.Method).IsEqualTo(ExtractionSource.JsonLd);
        await Assert.That(provenance.ImportId).IsEqualTo(import.Id);
        await Assert.That(provenance.ImportedAt).IsEqualTo(import.Snapshot!.FetchedAt);
        await Assert.That(provenance.ParserVersion).IsEqualTo(IngredientLineParser.Version);
    }

    [Test]
    public async Task The_import_records_that_it_was_saved_and_as_which_recipe()
    {
        var (sam, import) = await DraftImportAsync();

        var saved = await App.Send<Result<Recipe>>(CreateReviewedRecipe(sam, import.Id));

        var after = await ImportScenes.ReadAsync(App, sam, import.Id);
        await Assert.That(after.Status).IsEqualTo(ImportStatus.Saved);
        await Assert.That(after.RecipeId).IsEqualTo(saved.Value.Id);
    }

    [Test]
    public async Task Saving_the_same_import_twice_is_refused_the_second_time_and_makes_no_second_recipe()
    {
        var (sam, import) = await DraftImportAsync();
        await App.Send<Result<Recipe>>(CreateReviewedRecipe(sam, import.Id));

        var again = await App.Send<Result<Recipe>>(CreateReviewedRecipe(sam, import.Id, "Again"));

        await Assert.That(again.HasError<ImportAlreadySaved>()).IsTrue();
        await Assert.That(await CountRecipesAsync(sam)).IsEqualTo(1);
    }

    [Test]
    public async Task An_import_that_does_not_exist_is_refused_and_no_recipe_is_made()
    {
        var sam = await App.CreateHouseholdAsync();

        var saved = await App.Send<Result<Recipe>>(CreateReviewedRecipe(sam, Guid.NewGuid()));

        await Assert.That(saved.HasError<NoSuchImport>()).IsTrue();
        await Assert.That(await CountRecipesAsync(sam)).IsEqualTo(0);
    }

    [Test]
    public async Task An_import_of_another_household_is_refused_as_if_it_did_not_exist()
    {
        var (sam, import) = await DraftImportAsync();
        var alex = await App.CreateHouseholdAsync();

        var saved = await App.Send<Result<Recipe>>(CreateReviewedRecipe(alex, import.Id));

        await Assert.That(saved.HasError<NoSuchImport>()).IsTrue();
        await Assert.That(await CountRecipesAsync(alex)).IsEqualTo(0);
        var still = await ImportScenes.ReadAsync(App, sam, import.Id);
        await Assert.That(still.Status).IsEqualTo(ImportStatus.Drafted);
    }

    [Test]
    public async Task An_import_that_failed_has_no_draft_to_save_from()
    {
        var sam = await App.CreateHouseholdAsync();
        var url = App.Pages.CreateUrl();
        App.Pages.ServeHtml(url, "<html>Just a post</html>");
        var started = await ImportScenes.StartImportAsync(App, sam, url);
        var failed = await ImportScenes.WaitUntilSettledAsync(App, sam, started.Id);

        var saved = await App.Send<Result<Recipe>>(CreateReviewedRecipe(sam, failed.Id));

        await Assert.That(failed.Status).IsEqualTo(ImportStatus.Failed);
        await Assert.That(saved.HasError<ImportHasNoDraft>()).IsTrue();
        await Assert.That(await CountRecipesAsync(sam)).IsEqualTo(0);
    }

    [Test]
    public async Task A_recipe_that_is_not_valid_is_refused_and_leaves_the_import_drafted_to_try_again()
    {
        var (sam, import) = await DraftImportAsync();

        var refused = await App.Send<Result<Recipe>>(CreateReviewedRecipe(sam, import.Id, ""));
        var retried = await App.Send<Result<Recipe>>(CreateReviewedRecipe(sam, import.Id));

        await Assert.That(refused.HasError<RecipeInvalid>()).IsTrue();
        await Assert.That(retried.IsSuccess).IsTrue();
    }

    [Test]
    public async Task A_recipe_made_without_an_import_has_no_provenance()
    {
        var sam = await App.CreateHouseholdAsync();

        var made = await App.Send<Result<Recipe>>(CreateReviewedRecipe(sam, null));

        await Assert.That(made.Value.Provenance).IsNull();
    }

    [Test]
    public async Task Editing_or_restoring_a_recipe_keeps_its_provenance()
    {
        var (sam, import) = await DraftImportAsync();
        var saved = (await App.Send<Result<Recipe>>(CreateReviewedRecipe(sam, import.Id))).Value;

        var updated = await App.Send<Result<Recipe>>(
            new UpdateRecipe(sam, saved.Id, 1, "Better pancakes", [], [])
        );
        var restored = await App.Send<Result<Recipe>>(
            new RestoreRecipeVersion(sam, saved.Id, 1, 2)
        );

        await Assert.That(updated.Value.Provenance).IsEqualTo(saved.Provenance);
        await Assert.That(restored.Value.Provenance).IsEqualTo(saved.Provenance);
        var read = (await App.Send<Result<Recipe>>(new GetRecipe(sam, saved.Id))).Value;
        await Assert.That(read.Provenance).IsEqualTo(saved.Provenance);
    }
}
