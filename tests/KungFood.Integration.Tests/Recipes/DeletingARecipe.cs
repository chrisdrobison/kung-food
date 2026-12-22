using FluentResults;
using KungFood.Application.Imports;
using KungFood.Application.Recipes;
using KungFood.Domain.Households;
using KungFood.Domain.Imports;
using KungFood.Domain.Recipes;
using KungFood.Integration.Tests.Imports;
using KungFood.Integration.Tests.UseCases;
using KungFood.Repositories;

namespace KungFood.Integration.Tests.Recipes;

public class DeletingARecipe
{
    [ClassDataSource<UseCaseSystem>(Shared = SharedType.PerTestSession)]
    public required UseCaseSystem App { get; init; }

    private static IngredientGroupInput[] CreateEggGroups() =>
        [
            new IngredientGroupInput(
                null,
                [new IngredientLineInput("2 eggs", 2, 1, null, "eggs", null)]
            ),
        ];

    private static StepGroupInput[] CreateWhiskSteps() =>
        [new StepGroupInput(null, [new("Whisk.")])];

    private async Task<Recipe> CreateRecipeAsync(Caller who) =>
        (
            await App.Send<Result<Recipe>>(
                new CreateRecipe(who, "Omelette", CreateEggGroups(), CreateWhiskSteps())
            )
        ).Value;

    private Task<Result> DeleteAsync(Caller who, Guid recipeId) =>
        App.Send<Result>(new DeleteRecipe(who, recipeId));

    private async Task<int> CountRecipesAsync(Caller who) =>
        (await App.Send<Result<IReadOnlyList<RecipeListing>>>(new ListRecipes(who))).Value.Count;

    [Test]
    public async Task Deleting_a_recipe_written_by_hand_removes_it_and_its_history()
    {
        var sam = await App.CreateHouseholdAsync();
        var recipe = await CreateRecipeAsync(sam);
        await App.Send<Result<Recipe>>(
            new UpdateRecipe(sam, recipe.Id, 1, "Omelette 2", CreateEggGroups(), CreateWhiskSteps())
        );

        var deleted = await DeleteAsync(sam, recipe.Id);

        await Assert.That(deleted.IsSuccess).IsTrue();
        await Assert.That(await CountRecipesAsync(sam)).IsEqualTo(0);
        var read = await App.Send<Result<Recipe>>(new GetRecipe(sam, recipe.Id));
        await Assert.That(read.HasError<NoSuchRecipe>()).IsTrue();
        var versions = await App.Send<Result<IReadOnlyList<RecipeVersionListing>>>(
            new ListRecipeVersions(sam, recipe.Id)
        );
        await Assert.That(versions.HasError<NoSuchRecipe>()).IsTrue();
    }

    [Test]
    public async Task Another_households_recipe_and_one_that_does_not_exist_are_not_found_and_nothing_is_removed()
    {
        var (sam, alex) = await App.CreateTwoHouseholdsAsync();
        var recipe = await CreateRecipeAsync(sam);

        var theirs = await DeleteAsync(alex, recipe.Id);
        var missing = await DeleteAsync(sam, Guid.NewGuid());

        await Assert.That(theirs.HasError<NoSuchRecipe>()).IsTrue();
        await Assert.That(missing.HasError<NoSuchRecipe>()).IsTrue();
        await Assert.That(await CountRecipesAsync(sam)).IsEqualTo(1);
    }

    private const string Stew =
        "Smoky Lentil Stew\n\nIngredients\n1 cup brown lentils\n2 tbsp olive oil\n\nMethod\n1. Heat the oil.\n2. Add the lentils.\n";

    private static readonly DateTimeOffset Morning = new(2026, 12, 7, 9, 0, 0, TimeSpan.Zero);

    private async Task<(Recipe Recipe, Import Import, Uri Page)> ImportPageAsync(Caller who)
    {
        var page = App.Pages.CreateUrl();
        App.Pages.ServeHtml(page, ImportScenes.CreatePancakesHtml());
        var started = await ImportScenes.StartImportAsync(App, who, page);
        var import = await ImportScenes.WaitUntilSettledAsync(App, who, started.Id);
        var recipe = (
            await App.Send<Result<Recipe>>(
                new CreateRecipe(who, "Pancakes", CreateEggGroups(), CreateWhiskSteps(), import.Id)
            )
        ).Value;
        return (recipe, import, page);
    }

    private async Task<(Recipe Recipe, Import Import)> ImportTextAsync(Caller who)
    {
        var started = await App.Send<Result<Import>>(new StartImport(who, null, Stew));
        var import = await ImportScenes.WaitUntilSettledAsync(App, who, started.Value.Id);
        var recipe = (
            await App.Send<Result<Recipe>>(
                new CreateRecipe(
                    who,
                    "Smoky Lentil Stew",
                    CreateEggGroups(),
                    CreateWhiskSteps(),
                    import.Id
                )
            )
        ).Value;
        return (recipe, import);
    }

    [Test]
    public async Task A_recipe_edited_since_it_was_saved_is_deleted_without_a_confirmation_flag()
    {
        var sam = await App.CreateHouseholdAsync();
        var (recipe, _, _) = await ImportPageAsync(sam);
        await App.Send<Result<Recipe>>(
            new UpdateRecipe(sam, recipe.Id, 1, "Pancakes 2", CreateEggGroups(), CreateWhiskSteps())
        );

        var deleted = await DeleteAsync(sam, recipe.Id);

        await Assert.That(deleted.IsSuccess).IsTrue();
        await Assert.That(await CountRecipesAsync(sam)).IsEqualTo(0);
    }

    [Test]
    public async Task Deleting_an_imported_recipe_removes_the_saved_page_and_marks_the_import_with_who_and_when()
    {
        App.Clock.Set(Morning);
        var sam = await App.CreateHouseholdAsync();
        var (recipe, import, page) = await ImportPageAsync(sam);
        await Assert.That(App.Blobs.CountHeldBlobs(sam.HouseholdId)).IsEqualTo(1);
        App.Clock.Advance(TimeSpan.FromHours(2));

        var deleted = await DeleteAsync(sam, recipe.Id);

        await Assert.That(deleted.IsSuccess).IsTrue();
        await Assert.That(App.Blobs.CountHeldBlobs(sam.HouseholdId)).IsEqualTo(0);
        var kept = await ImportScenes.ReadAsync(App, sam, import.Id);
        await Assert.That(kept.Status).IsEqualTo(ImportStatus.RecipeDeleted);
        await Assert.That(kept.SourceUrl).IsEqualTo(page);
        await Assert.That(kept.StartedBy).IsEqualTo(sam.AccountId);
        await Assert.That(kept.RecipeDeletedBy).IsEqualTo(sam.AccountId);
        await Assert.That(kept.RecipeDeletedAt).IsEqualTo(import.StartedAt + TimeSpan.FromHours(2));
        await Assert.That(kept.Snapshot).IsNull();
        await Assert.That(kept.Draft).IsNull();
        await Assert.That(kept.RecipeId).IsNull();
    }

    [Test]
    public async Task Deleting_the_recipe_of_a_pasted_text_import_removes_the_text_and_marks_the_import()
    {
        var sam = await App.CreateHouseholdAsync();
        var (recipe, import) = await ImportTextAsync(sam);

        var deleted = await DeleteAsync(sam, recipe.Id);

        await Assert.That(deleted.IsSuccess).IsTrue();
        await Assert.That(App.Blobs.CountHeldBlobs(sam.HouseholdId)).IsEqualTo(0);
        var kept = await ImportScenes.ReadAsync(App, sam, import.Id);
        await Assert.That(kept.Status).IsEqualTo(ImportStatus.RecipeDeleted);
        await Assert.That(kept.Kind).IsEqualTo(ImportSourceKind.Text);
        await Assert.That(kept.Snapshot).IsNull();
        await Assert.That(kept.Text).IsNull();
    }

    [Test]
    public async Task Another_households_delete_leaves_the_saved_page_and_the_import_as_they_were()
    {
        var (sam, alex) = await App.CreateTwoHouseholdsAsync();
        var (recipe, import, _) = await ImportPageAsync(sam);

        var deleted = await DeleteAsync(alex, recipe.Id);

        await Assert.That(deleted.IsFailed).IsTrue();
        await Assert.That(App.Blobs.CountHeldBlobs(sam.HouseholdId)).IsEqualTo(1);
        await Assert
            .That((await ImportScenes.ReadAsync(App, sam, import.Id)).Status)
            .IsEqualTo(ImportStatus.Saved);
    }

    [Test]
    public async Task Deleting_twice_is_not_found_the_second_time_and_changes_nothing()
    {
        App.Clock.Set(Morning);
        var sam = await App.CreateHouseholdAsync();
        var (recipe, import, _) = await ImportPageAsync(sam);
        await DeleteAsync(sam, recipe.Id);
        var first = await ImportScenes.ReadAsync(App, sam, import.Id);
        App.Clock.Advance(TimeSpan.FromHours(1));

        var second = await DeleteAsync(sam, recipe.Id);

        await Assert.That(second.HasError<NoSuchRecipe>()).IsTrue();
        await Assert
            .That((await ImportScenes.ReadAsync(App, sam, import.Id)).RecipeDeletedAt)
            .IsEqualTo(first.RecipeDeletedAt);
    }

    [Test]
    public async Task A_failed_removal_of_the_page_does_not_bring_the_recipe_back_and_the_delete_still_succeeds()
    {
        var sam = await App.CreateHouseholdAsync();
        var (recipe, import, _) = await ImportPageAsync(sam);
        App.Blobs.RefuseRemovals(sam.HouseholdId);

        var deleted = await DeleteAsync(sam, recipe.Id);

        await Assert.That(deleted.IsSuccess).IsTrue();
        await Assert.That(await CountRecipesAsync(sam)).IsEqualTo(0);
        await Assert
            .That((await ImportScenes.ReadAsync(App, sam, import.Id)).Status)
            .IsEqualTo(ImportStatus.RecipeDeleted);
    }

    [Test]
    public async Task A_saved_import_whose_recipe_is_already_gone_is_finished_by_a_rerun()
    {
        var sam = await App.CreateHouseholdAsync();
        var (recipe, import, _) = await ImportPageAsync(sam);
        await App.UsePortAsync<IRecipeRepository, bool>(recipes =>
            recipes.RemoveAsync(sam.HouseholdId, recipe.Id)
        );

        var rerun = await DeleteAsync(sam, recipe.Id);

        await Assert.That(rerun.IsSuccess).IsTrue();
        await Assert
            .That((await ImportScenes.ReadAsync(App, sam, import.Id)).Status)
            .IsEqualTo(ImportStatus.RecipeDeleted);
        await Assert.That(App.Blobs.CountHeldBlobs(sam.HouseholdId)).IsEqualTo(0);
        var again = await DeleteAsync(sam, recipe.Id);
        await Assert.That(again.HasError<NoSuchRecipe>()).IsTrue();
    }
}
