using FluentResults;
using KungFood.Application.Imports;
using KungFood.Application.Recipes;
using KungFood.Domain.Imports;
using KungFood.Domain.Recipes;
using KungFood.Repositories;
using KungFood.Specs.Eaters;
using KungFood.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace KungFood.Specs.Imports;

public class UndoingAnImport
{
    private static async Task<(SpecSystem System, SignedUpAccount Sam, Import Import)> DraftedAsync(
        Action<IServiceCollection>? replace = null
    )
    {
        var system = await ImportsSystem.StartAsync(replace: replace);
        var sam = await SignedUpAccount.RegisterAsync(system, "sam@example.com", "Sam");
        var page = ImportsSystem.PageOf("<html>Pancakes</html>");
        system.Fake<FakePageFetcher>().Serve(ImportsSystem.Page, page);
        system.Fake<FakeRecipePageReader>().Serve(page.FinalUrl, ImportsSystem.Pancakes());
        var started = await ImportsSystem.StartedAsync(system, sam.Caller, ImportsSystem.Page);
        return (system, sam, await ImportsSystem.SettledAsync(system, sam.Caller, started.Id));
    }

    private static async Task<Recipe> SavedAsync(
        SpecSystem system,
        SignedUpAccount sam,
        Import import
    ) =>
        (
            await system.Send<Result<Recipe>>(
                new CreateRecipe(
                    sam.Caller,
                    "Pancakes",
                    [
                        new IngredientGroupDraft(
                            null,
                            [new IngredientLineDraft("2 eggs", 2, 1, null, "eggs", null)]
                        ),
                    ],
                    [new StepGroupDraft(null, [new("Whisk.")])],
                    import.Id
                )
            )
        ).Value;

    private static Task<Result<Recipe>> EditAsync(
        SpecSystem system,
        SignedUpAccount sam,
        Recipe recipe,
        int version
    ) =>
        system.Send<Result<Recipe>>(
            new UpdateRecipe(sam.Caller, recipe.Id, version, $"Pancakes {version}", [], [])
        );

    private static Task<Result<Import>> UndoAsync(
        SpecSystem system,
        SignedUpAccount who,
        Guid importId,
        bool confirm = false
    ) => system.Send<Result<Import>>(new UndoImport(who.Caller, importId, confirm));

    private static async Task<int> RecipeCountAsync(SpecSystem system, SignedUpAccount who) =>
        (await system.Send<IReadOnlyList<RecipeListing>>(new ListRecipes(who.Caller))).Count;

    [Test]
    public async Task Undoing_a_saved_import_removes_the_recipe_and_leaves_the_library_as_before()
    {
        var (system, sam, import) = await DraftedAsync();
        await using var _ = system;
        var recipe = await SavedAsync(system, sam, import);

        var undone = await UndoAsync(system, sam, import.Id);

        await Assert.That(undone.IsSuccess).IsTrue();
        await Assert.That(await RecipeCountAsync(system, sam)).IsEqualTo(0);
        var read = await system.Send<Result<Recipe>>(new GetRecipe(sam.Caller, recipe.Id));
        await Assert.That(read.HasError<NoSuchRecipe>()).IsTrue();
        var versions = await system.Send<Result<IReadOnlyList<RecipeVersionListing>>>(
            new ListRecipeVersions(sam.Caller, recipe.Id)
        );
        await Assert.That(versions.HasError<NoSuchRecipe>()).IsTrue();
    }

    [Test]
    public async Task Undoing_removes_the_saved_copy_of_the_page()
    {
        var (system, sam, import) = await DraftedAsync();
        await using var _ = system;
        await SavedAsync(system, sam, import);
        var blobs = system.Fake<InMemoryBlobStore>();
        await Assert.That(blobs.Count).IsEqualTo(1);

        await UndoAsync(system, sam, import.Id);

        await Assert.That(blobs.Count).IsEqualTo(0);
    }

    [Test]
    public async Task The_import_stays_as_a_record_that_says_it_was_undone_by_whom_and_when()
    {
        var (system, sam, import) = await DraftedAsync();
        await using var _ = system;
        await SavedAsync(system, sam, import);
        system.Fake<FakeClock>().Advance(TimeSpan.FromHours(2));

        var undone = await UndoAsync(system, sam, import.Id);

        var kept = (await system.Send<Result<Import>>(new GetImport(sam.Caller, import.Id))).Value;
        await Assert.That(kept).IsEqualTo(undone.Value);
        await Assert.That(kept.Status).IsEqualTo(ImportStatus.Undone);
        await Assert.That(kept.SourceUrl).IsEqualTo(ImportsSystem.Page);
        await Assert.That(kept.StartedBy).IsEqualTo(sam.AccountId);
        await Assert.That(kept.UndoneBy).IsEqualTo(sam.AccountId);
        await Assert.That(kept.UndoneAt).IsEqualTo(import.StartedAt + TimeSpan.FromHours(2));
        await Assert.That(kept.Snapshot).IsNull();
        await Assert.That(kept.Draft).IsNull();
        await Assert.That(kept.RecipeId).IsNull();
    }

    [Test]
    public async Task A_recipe_edited_after_the_import_is_not_removed_until_the_member_confirms_and_the_refusal_counts_the_edits()
    {
        var (system, sam, import) = await DraftedAsync();
        await using var _ = system;
        var recipe = await SavedAsync(system, sam, import);
        await EditAsync(system, sam, recipe, 1);
        await EditAsync(system, sam, recipe, 2);

        var refused = await UndoAsync(system, sam, import.Id);

        await Assert.That(refused.HasError<ImportHasEdits>()).IsTrue();
        await Assert.That(refused.Errors.OfType<ImportHasEdits>().Single().Edits).IsEqualTo(2);
        await Assert.That(await RecipeCountAsync(system, sam)).IsEqualTo(1);
        await Assert.That(system.Fake<InMemoryBlobStore>().Count).IsEqualTo(1);
        var still = (await system.Send<Result<Import>>(new GetImport(sam.Caller, import.Id))).Value;
        await Assert.That(still.Status).IsEqualTo(ImportStatus.Saved);
    }

    [Test]
    public async Task A_recipe_edited_after_the_import_is_removed_when_the_member_confirms_losing_the_edits()
    {
        var (system, sam, import) = await DraftedAsync();
        await using var _ = system;
        var recipe = await SavedAsync(system, sam, import);
        await EditAsync(system, sam, recipe, 1);

        var undone = await UndoAsync(system, sam, import.Id, confirm: true);

        await Assert.That(undone.IsSuccess).IsTrue();
        await Assert.That(await RecipeCountAsync(system, sam)).IsEqualTo(0);
        await Assert.That(system.Fake<InMemoryBlobStore>().Count).IsEqualTo(0);
    }

    [Test]
    public async Task Confirming_changes_nothing_for_a_recipe_that_was_never_edited()
    {
        var (system, sam, import) = await DraftedAsync();
        await using var _ = system;
        await SavedAsync(system, sam, import);

        var undone = await UndoAsync(system, sam, import.Id, confirm: true);

        await Assert.That(undone.IsSuccess).IsTrue();
        await Assert.That(await RecipeCountAsync(system, sam)).IsEqualTo(0);
    }

    [Test]
    public async Task An_import_of_another_household_is_not_found_and_nothing_is_removed()
    {
        var (system, sam, import) = await DraftedAsync();
        await using var _ = system;
        await SavedAsync(system, sam, import);
        var alex = await SignedUpAccount.RegisterAsync(system, "alex@example.com", "Alex");

        var undone = await UndoAsync(system, alex, import.Id, confirm: true);

        await Assert.That(undone.HasError<NoSuchImport>()).IsTrue();
        await Assert.That(await RecipeCountAsync(system, sam)).IsEqualTo(1);
        await Assert.That(system.Fake<InMemoryBlobStore>().Count).IsEqualTo(1);
        var still = (await system.Send<Result<Import>>(new GetImport(sam.Caller, import.Id))).Value;
        await Assert.That(still.Status).IsEqualTo(ImportStatus.Saved);
    }

    [Test]
    public async Task An_import_that_does_not_exist_is_not_found()
    {
        await using var system = await ImportsSystem.StartAsync();
        var sam = await SignedUpAccount.RegisterAsync(system, "sam@example.com", "Sam");

        var undone = await UndoAsync(system, sam, Guid.NewGuid());

        await Assert.That(undone.HasError<NoSuchImport>()).IsTrue();
    }

    [Test]
    public async Task A_second_undo_is_refused_as_not_saved_and_changes_nothing()
    {
        var (system, sam, import) = await DraftedAsync();
        await using var _ = system;
        await SavedAsync(system, sam, import);
        var first = await UndoAsync(system, sam, import.Id);
        system.Fake<FakeClock>().Advance(TimeSpan.FromHours(1));

        var second = await UndoAsync(system, sam, import.Id, confirm: true);

        await Assert.That(second.HasError<ImportNotSaved>()).IsTrue();
        var kept = (await system.Send<Result<Import>>(new GetImport(sam.Caller, import.Id))).Value;
        await Assert.That(kept.UndoneAt).IsEqualTo(first.Value.UndoneAt);
    }

    [Test]
    public async Task An_import_that_is_drafted_is_not_saved_and_is_left_alone()
    {
        var (system, sam, import) = await DraftedAsync();
        await using var _ = system;

        var undone = await UndoAsync(system, sam, import.Id);

        await Assert.That(undone.HasError<ImportNotSaved>()).IsTrue();
        var kept = (await system.Send<Result<Import>>(new GetImport(sam.Caller, import.Id))).Value;
        await Assert.That(kept.Status).IsEqualTo(ImportStatus.Drafted);
        await Assert.That(system.Fake<InMemoryBlobStore>().Count).IsEqualTo(1);
    }

    [Test]
    public async Task An_import_that_failed_is_not_saved_and_keeps_its_snapshot()
    {
        await using var system = await ImportsSystem.StartAsync();
        var sam = await SignedUpAccount.RegisterAsync(system, "sam@example.com", "Sam");
        system
            .Fake<FakePageFetcher>()
            .Serve(ImportsSystem.Page, ImportsSystem.PageOf("<html>Just a post</html>"));
        var started = await ImportsSystem.StartedAsync(system, sam.Caller, ImportsSystem.Page);
        var failed = await ImportsSystem.SettledAsync(system, sam.Caller, started.Id);

        var undone = await UndoAsync(system, sam, failed.Id);

        await Assert.That(failed.Status).IsEqualTo(ImportStatus.Failed);
        await Assert.That(undone.HasError<ImportNotSaved>()).IsTrue();
        await Assert.That(system.Fake<InMemoryBlobStore>().Count).IsEqualTo(1);
    }

    [Test]
    public async Task A_failed_removal_of_the_page_does_not_bring_the_recipe_back_and_the_undo_still_answers_undone()
    {
        var (system, sam, import) = await DraftedAsync(services =>
            services.AddSingleton<IBlobStore>(sp => new RefusingBlobRemoval(
                sp.GetRequiredService<InMemoryBlobStore>()
            ))
        );
        await using var _ = system;
        await SavedAsync(system, sam, import);

        var undone = await UndoAsync(system, sam, import.Id);

        await Assert.That(undone.IsSuccess).IsTrue();
        await Assert.That(undone.Value.Status).IsEqualTo(ImportStatus.Undone);
        await Assert.That(await RecipeCountAsync(system, sam)).IsEqualTo(0);
    }

    [Test]
    public async Task A_saved_import_whose_recipe_is_already_gone_is_finished_by_a_rerun()
    {
        var (system, sam, import) = await DraftedAsync();
        await using var _ = system;
        var recipe = await SavedAsync(system, sam, import);
        await system
            .Fake<Recipes.InMemoryRecipeRepository>()
            .RemoveAsync(sam.Caller.HouseholdId, recipe.Id);

        var undone = await UndoAsync(system, sam, import.Id);

        await Assert.That(undone.IsSuccess).IsTrue();
        await Assert.That(undone.Value.Status).IsEqualTo(ImportStatus.Undone);
        await Assert.That(system.Fake<InMemoryBlobStore>().Count).IsEqualTo(0);
    }
}
