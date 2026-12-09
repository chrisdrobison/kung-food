using FluentResults;
using KungFood.Application.Imports;
using KungFood.Application.Recipes;
using KungFood.Domain.Imports;
using KungFood.Domain.Recipes;
using KungFood.Kitchen;
using KungFood.Specs.Eaters;

namespace KungFood.Specs.Imports;

public class SavingAnImport
{
    private static async Task<(SpecSystem System, SignedUpAccount Sam, Import Import)> DraftedAsync(
        Uri? finalUrl = null
    )
    {
        var system = await ImportsSystem.StartAsync();
        var sam = await SignedUpAccount.RegisterAsync(system, "sam@example.com", "Sam");
        var page = ImportsSystem.PageOf("<html>Pancakes</html>", finalUrl);
        system.Fake<FakePageFetcher>().Serve(ImportsSystem.Page, page);
        system.Fake<FakeRecipePageReader>().Serve(page.FinalUrl, ImportsSystem.Pancakes());
        var started = await ImportsSystem.StartedAsync(system, sam.Caller, ImportsSystem.Page);
        return (system, sam, await ImportsSystem.SettledAsync(system, sam.Caller, started.Id));
    }

    private static CreateRecipe Reviewed(
        SignedUpAccount sam,
        Guid? importId,
        string title = "Pancakes"
    ) =>
        new(
            sam.Caller,
            title,
            [
                new IngredientGroupDraft(
                    null,
                    [new IngredientLineDraft("2 eggs, beaten", 2, 1, null, "eggs", "beaten")]
                ),
            ],
            [new StepGroupDraft(null, [new("Whisk.")])],
            importId
        );

    private static async Task<int> RecipeCountAsync(SpecSystem system, SignedUpAccount who) =>
        (
            (
                await system.Send<Result<IReadOnlyList<RecipeListing>>>(new ListRecipes(who.Caller))
            ).Value
        ).Count;

    [Test]
    public async Task Saving_a_drafted_import_makes_a_recipe_from_what_the_member_sent_not_from_the_stored_draft()
    {
        var (system, sam, import) = await DraftedAsync();
        await using var _ = system;

        var saved = await system.Send<Result<Recipe>>(Reviewed(sam, import.Id, "My pancakes"));

        await Assert.That(saved.IsSuccess).IsTrue();
        var recipe = (
            await system.Send<Result<Recipe>>(new GetRecipe(sam.Caller, saved.Value.Id))
        ).Value;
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
        var (system, sam, import) = await DraftedAsync();
        await using var _ = system;

        var saved = await system.Send<Result<Recipe>>(
            Reviewed(sam, import.Id) with
            {
                Facts = new RecipeFactsDraft(
                    new YieldDraft(6, 1, null, null, "servings"),
                    10,
                    30,
                    null,
                    ["Serve warm."]
                ),
            }
        );

        var recipe = (
            await system.Send<Result<Recipe>>(new GetRecipe(sam.Caller, saved.Value.Id))
        ).Value;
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
        var (system, sam, import) = await DraftedAsync();
        await using var _ = system;

        var saved = await system.Send<Result<Recipe>>(Reviewed(sam, import.Id));

        await Assert.That(saved.Value.Yield).IsNull();
        await Assert.That(saved.Value.PrepMinutes).IsNull();
        await Assert.That(saved.Value.Notes).IsEmpty();
    }

    [Test]
    public async Task The_recipe_carries_provenance_stamped_from_the_import_its_final_address_method_snapshot_time_and_the_parser_version()
    {
        var final = new Uri("https://www.recipes.example/pancakes-final");
        var (system, sam, import) = await DraftedAsync(final);
        await using var _ = system;

        var saved = await system.Send<Result<Recipe>>(Reviewed(sam, import.Id));

        var provenance = (
            await system.Send<Result<Recipe>>(new GetRecipe(sam.Caller, saved.Value.Id))
        )
            .Value
            .Provenance!;
        await Assert.That(provenance.SourceUrl).IsEqualTo(final);
        await Assert.That(provenance.Method).IsEqualTo(ExtractedMethod.JsonLd);
        await Assert.That(provenance.ImportId).IsEqualTo(import.Id);
        await Assert.That(provenance.ImportedAt).IsEqualTo(import.Snapshot!.FetchedAt);
        await Assert.That(provenance.ParserVersion).IsEqualTo(IngredientLineParser.Version);
    }

    [Test]
    public async Task The_import_records_that_it_was_saved_and_as_which_recipe()
    {
        var (system, sam, import) = await DraftedAsync();
        await using var _ = system;

        var saved = await system.Send<Result<Recipe>>(Reviewed(sam, import.Id));

        var after = (await system.Send<Result<Import>>(new GetImport(sam.Caller, import.Id))).Value;
        await Assert.That(after.Status).IsEqualTo(ImportStatus.Saved);
        await Assert.That(after.RecipeId).IsEqualTo(saved.Value.Id);
    }

    [Test]
    public async Task Saving_the_same_import_twice_is_refused_the_second_time_and_makes_no_second_recipe()
    {
        var (system, sam, import) = await DraftedAsync();
        await using var _ = system;
        await system.Send<Result<Recipe>>(Reviewed(sam, import.Id));

        var again = await system.Send<Result<Recipe>>(Reviewed(sam, import.Id, "Again"));

        await Assert.That(again.HasError<ImportAlreadySaved>()).IsTrue();
        await Assert.That(await RecipeCountAsync(system, sam)).IsEqualTo(1);
    }

    [Test]
    public async Task An_import_that_does_not_exist_is_refused_and_no_recipe_is_made()
    {
        await using var system = await ImportsSystem.StartAsync();
        var sam = await SignedUpAccount.RegisterAsync(system, "sam@example.com", "Sam");

        var saved = await system.Send<Result<Recipe>>(Reviewed(sam, Guid.NewGuid()));

        await Assert.That(saved.HasError<NoSuchImport>()).IsTrue();
        await Assert.That(await RecipeCountAsync(system, sam)).IsEqualTo(0);
    }

    [Test]
    public async Task An_import_of_another_household_is_refused_as_if_it_did_not_exist()
    {
        var (system, sam, import) = await DraftedAsync();
        await using var _ = system;
        var alex = await SignedUpAccount.RegisterAsync(system, "alex@example.com", "Alex");

        var saved = await system.Send<Result<Recipe>>(Reviewed(alex, import.Id));

        await Assert.That(saved.HasError<NoSuchImport>()).IsTrue();
        await Assert.That(await RecipeCountAsync(system, alex)).IsEqualTo(0);
        var still = (await system.Send<Result<Import>>(new GetImport(sam.Caller, import.Id))).Value;
        await Assert.That(still.Status).IsEqualTo(ImportStatus.Drafted);
    }

    [Test]
    public async Task An_import_that_failed_has_no_draft_to_save_from()
    {
        await using var system = await ImportsSystem.StartAsync();
        var sam = await SignedUpAccount.RegisterAsync(system, "sam@example.com", "Sam");
        system
            .Fake<FakePageFetcher>()
            .Serve(ImportsSystem.Page, ImportsSystem.PageOf("<html>Just a post</html>"));
        var started = await ImportsSystem.StartedAsync(system, sam.Caller, ImportsSystem.Page);
        var failed = await ImportsSystem.SettledAsync(system, sam.Caller, started.Id);

        var saved = await system.Send<Result<Recipe>>(Reviewed(sam, failed.Id));

        await Assert.That(failed.Status).IsEqualTo(ImportStatus.Failed);
        await Assert.That(saved.HasError<ImportHasNoDraft>()).IsTrue();
        await Assert.That(await RecipeCountAsync(system, sam)).IsEqualTo(0);
    }

    [Test]
    public async Task A_recipe_that_is_not_valid_is_refused_and_leaves_the_import_drafted_to_try_again()
    {
        var (system, sam, import) = await DraftedAsync();
        await using var _ = system;

        var refused = await system.Send<Result<Recipe>>(Reviewed(sam, import.Id, ""));
        var retried = await system.Send<Result<Recipe>>(Reviewed(sam, import.Id));

        await Assert.That(refused.HasError<RecipeInvalid>()).IsTrue();
        await Assert.That(retried.IsSuccess).IsTrue();
    }

    [Test]
    public async Task A_recipe_made_without_an_import_has_no_provenance()
    {
        var (system, sam, _) = await DraftedAsync();
        await using var __ = system;

        var made = await system.Send<Result<Recipe>>(Reviewed(sam, null));

        await Assert.That(made.Value.Provenance).IsNull();
    }

    [Test]
    public async Task Editing_or_restoring_a_recipe_keeps_its_provenance()
    {
        var (system, sam, import) = await DraftedAsync();
        await using var _ = system;
        var saved = (await system.Send<Result<Recipe>>(Reviewed(sam, import.Id))).Value;

        var updated = await system.Send<Result<Recipe>>(
            new UpdateRecipe(sam.Caller, saved.Id, 1, "Better pancakes", [], [])
        );
        var restored = await system.Send<Result<Recipe>>(
            new RestoreRecipeVersion(sam.Caller, saved.Id, 1, 2)
        );

        await Assert.That(updated.Value.Provenance).IsEqualTo(saved.Provenance);
        await Assert.That(restored.Value.Provenance).IsEqualTo(saved.Provenance);
        var read = (await system.Send<Result<Recipe>>(new GetRecipe(sam.Caller, saved.Id))).Value;
        await Assert.That(read.Provenance).IsEqualTo(saved.Provenance);
    }
}
