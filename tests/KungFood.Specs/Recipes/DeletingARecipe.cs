using FluentResults;
using KungFood.Application.Imports;
using KungFood.Application.Recipes;
using KungFood.Domain.Imports;
using KungFood.Domain.Recipes;
using KungFood.Repositories;
using KungFood.Specs.Eaters;
using KungFood.Specs.Imports;
using KungFood.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace KungFood.Specs.Recipes;

public class DeletingARecipe
{
    private const string Stew =
        "Smoky Lentil Stew\n\nIngredients\n1 cup brown lentils\n2 tbsp olive oil\n\nMethod\n1. Heat the oil.\n2. Add the lentils.\n";

    private static IngredientGroupDraft[] Eggs() =>
        [
            new IngredientGroupDraft(
                null,
                [new IngredientLineDraft("2 eggs", 2, 1, null, "eggs", null)]
            ),
        ];

    private static StepGroupDraft[] Whisk() => [new StepGroupDraft(null, [new("Whisk.")])];

    private static async Task<(SpecSystem System, SignedUpAccount Sam)> StartAsync(
        Action<IServiceCollection>? replace = null
    )
    {
        var system = await ImportsSystem.StartAsync(replace: replace);
        return (system, await SignedUpAccount.RegisterAsync(system, "sam@example.com", "Sam"));
    }

    private static async Task<Recipe> WrittenAsync(SpecSystem system, SignedUpAccount who) =>
        (
            await system.Send<Result<Recipe>>(
                new CreateRecipe(who.Caller, "Omelette", Eggs(), Whisk())
            )
        ).Value;

    private static async Task<(Recipe Recipe, Import Import)> ImportedAsync(
        SpecSystem system,
        SignedUpAccount who
    )
    {
        var page = ImportsSystem.PageOf("<html>Pancakes</html>");
        system.Fake<FakePageFetcher>().Serve(ImportsSystem.Page, page);
        system.Fake<FakeRecipePageReader>().Serve(page.FinalUrl, ImportsSystem.Pancakes());
        var started = await ImportsSystem.StartedAsync(system, who.Caller, ImportsSystem.Page);
        var import = await ImportsSystem.SettledAsync(system, who.Caller, started.Id);
        var recipe = (
            await system.Send<Result<Recipe>>(
                new CreateRecipe(who.Caller, "Pancakes", Eggs(), Whisk(), import.Id)
            )
        ).Value;
        return (recipe, import);
    }

    private static async Task<(Recipe Recipe, Import Import)> PastedAsync(
        SpecSystem system,
        SignedUpAccount who
    )
    {
        var started = await system.Send<Result<Import>>(new StartImport(who.Caller, null, Stew));
        var import = await ImportsSystem.SettledAsync(system, who.Caller, started.Value.Id);
        var recipe = (
            await system.Send<Result<Recipe>>(
                new CreateRecipe(who.Caller, "Smoky Lentil Stew", Eggs(), Whisk(), import.Id)
            )
        ).Value;
        return (recipe, import);
    }

    private static Task<Result> DeleteAsync(
        SpecSystem system,
        SignedUpAccount who,
        Guid recipeId
    ) => system.Send<Result>(new DeleteRecipe(who.Caller, recipeId));

    private static async Task<Import> ImportOf(SpecSystem system, SignedUpAccount who, Guid id) =>
        (await system.Send<Result<Import>>(new GetImport(who.Caller, id))).Value;

    private static async Task<int> RecipeCountAsync(SpecSystem system, SignedUpAccount who) =>
        (
            (
                await system.Send<Result<IReadOnlyList<RecipeListing>>>(new ListRecipes(who.Caller))
            ).Value
        ).Count;

    [Test]
    public async Task Deleting_a_recipe_written_by_hand_removes_it_and_its_history()
    {
        var (system, sam) = await StartAsync();
        await using var _ = system;
        var recipe = await WrittenAsync(system, sam);
        await system.Send<Result<Recipe>>(
            new UpdateRecipe(sam.Caller, recipe.Id, 1, "Omelette 2", Eggs(), Whisk())
        );

        var deleted = await DeleteAsync(system, sam, recipe.Id);

        await Assert.That(deleted.IsSuccess).IsTrue();
        await Assert.That(await RecipeCountAsync(system, sam)).IsEqualTo(0);
        var read = await system.Send<Result<Recipe>>(new GetRecipe(sam.Caller, recipe.Id));
        await Assert.That(read.HasError<NoSuchRecipe>()).IsTrue();
        var versions = await system.Send<Result<IReadOnlyList<RecipeVersionListing>>>(
            new ListRecipeVersions(sam.Caller, recipe.Id)
        );
        await Assert.That(versions.HasError<NoSuchRecipe>()).IsTrue();
    }

    [Test]
    public async Task A_recipe_edited_since_it_was_saved_is_deleted_without_a_confirmation_flag()
    {
        var (system, sam) = await StartAsync();
        await using var _ = system;
        var (recipe, _) = await ImportedAsync(system, sam);
        await system.Send<Result<Recipe>>(
            new UpdateRecipe(sam.Caller, recipe.Id, 1, "Pancakes 2", Eggs(), Whisk())
        );

        var deleted = await DeleteAsync(system, sam, recipe.Id);

        await Assert.That(deleted.IsSuccess).IsTrue();
        await Assert.That(await RecipeCountAsync(system, sam)).IsEqualTo(0);
    }

    [Test]
    public async Task Deleting_an_imported_recipe_removes_the_saved_page_and_marks_the_import_with_who_and_when()
    {
        var (system, sam) = await StartAsync();
        await using var _ = system;
        var (recipe, import) = await ImportedAsync(system, sam);
        var blobs = system.Fake<InMemoryBlobStore>();
        await Assert.That(blobs.Count).IsEqualTo(1);
        system.Fake<FakeClock>().Advance(TimeSpan.FromHours(2));

        var deleted = await DeleteAsync(system, sam, recipe.Id);

        await Assert.That(deleted.IsSuccess).IsTrue();
        await Assert.That(blobs.Count).IsEqualTo(0);
        var kept = await ImportOf(system, sam, import.Id);
        await Assert.That(kept.Status).IsEqualTo(ImportStatus.RecipeDeleted);
        await Assert.That(kept.SourceUrl).IsEqualTo(ImportsSystem.Page);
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
        var (system, sam) = await StartAsync();
        await using var _ = system;
        var (recipe, import) = await PastedAsync(system, sam);

        var deleted = await DeleteAsync(system, sam, recipe.Id);

        await Assert.That(deleted.IsSuccess).IsTrue();
        await Assert.That(system.Fake<InMemoryBlobStore>().Count).IsEqualTo(0);
        var kept = await ImportOf(system, sam, import.Id);
        await Assert.That(kept.Status).IsEqualTo(ImportStatus.RecipeDeleted);
        await Assert.That(kept.Kind).IsEqualTo(ImportSourceKind.Text);
        await Assert.That(kept.Snapshot).IsNull();
        await Assert.That(kept.Text).IsNull();
    }

    [Test]
    public async Task Another_households_recipe_is_not_found_and_nothing_is_removed()
    {
        var (system, sam) = await StartAsync();
        await using var _ = system;
        var (recipe, import) = await ImportedAsync(system, sam);
        var alex = await SignedUpAccount.RegisterAsync(system, "alex@example.com", "Alex");

        var deleted = await DeleteAsync(system, alex, recipe.Id);

        await Assert.That(deleted.HasError<NoSuchRecipe>()).IsTrue();
        await Assert.That(await RecipeCountAsync(system, sam)).IsEqualTo(1);
        await Assert.That(system.Fake<InMemoryBlobStore>().Count).IsEqualTo(1);
        await Assert
            .That((await ImportOf(system, sam, import.Id)).Status)
            .IsEqualTo(ImportStatus.Saved);
    }

    [Test]
    public async Task A_recipe_that_does_not_exist_is_not_found()
    {
        var (system, sam) = await StartAsync();
        await using var _ = system;

        var deleted = await DeleteAsync(system, sam, Guid.NewGuid());

        await Assert.That(deleted.HasError<NoSuchRecipe>()).IsTrue();
    }

    [Test]
    public async Task Deleting_twice_is_not_found_the_second_time_and_changes_nothing()
    {
        var (system, sam) = await StartAsync();
        await using var _ = system;
        var (recipe, import) = await ImportedAsync(system, sam);
        await DeleteAsync(system, sam, recipe.Id);
        var first = await ImportOf(system, sam, import.Id);
        system.Fake<FakeClock>().Advance(TimeSpan.FromHours(1));

        var second = await DeleteAsync(system, sam, recipe.Id);

        await Assert.That(second.HasError<NoSuchRecipe>()).IsTrue();
        await Assert
            .That((await ImportOf(system, sam, import.Id)).RecipeDeletedAt)
            .IsEqualTo(first.RecipeDeletedAt);
    }

    [Test]
    public async Task A_failed_removal_of_the_page_does_not_bring_the_recipe_back_and_the_delete_still_succeeds()
    {
        var (system, sam) = await StartAsync(services =>
            services.AddSingleton<IBlobStore>(sp => new RefusingBlobRemoval(
                sp.GetRequiredService<InMemoryBlobStore>()
            ))
        );
        await using var _ = system;
        var (recipe, import) = await ImportedAsync(system, sam);

        var deleted = await DeleteAsync(system, sam, recipe.Id);

        await Assert.That(deleted.IsSuccess).IsTrue();
        await Assert.That(await RecipeCountAsync(system, sam)).IsEqualTo(0);
        await Assert
            .That((await ImportOf(system, sam, import.Id)).Status)
            .IsEqualTo(ImportStatus.RecipeDeleted);
    }

    [Test]
    public async Task A_saved_import_whose_recipe_is_already_gone_is_finished_by_a_rerun()
    {
        var (system, sam) = await StartAsync();
        await using var _ = system;
        var (recipe, import) = await ImportedAsync(system, sam);
        await system
            .Fake<InMemoryRecipeRepository>()
            .RemoveAsync(sam.Caller.HouseholdId, recipe.Id);

        var rerun = await DeleteAsync(system, sam, recipe.Id);

        await Assert.That(rerun.IsSuccess).IsTrue();
        await Assert
            .That((await ImportOf(system, sam, import.Id)).Status)
            .IsEqualTo(ImportStatus.RecipeDeleted);
        await Assert.That(system.Fake<InMemoryBlobStore>().Count).IsEqualTo(0);
        var again = await DeleteAsync(system, sam, recipe.Id);
        await Assert.That(again.HasError<NoSuchRecipe>()).IsTrue();
    }
}
