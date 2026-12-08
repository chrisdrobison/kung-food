using FluentResults;
using KungFood.Application.Recipes;
using KungFood.Domain.Recipes;
using KungFood.Specs.Eaters;
using KungFood.Specs.Households;
using static KungFood.Specs.Recipes.RecipeHistoryFixtures;

namespace KungFood.Specs.Recipes;

public class LinkingIngredientsInSteps
{
    private const string Whisk = "Whisk the eggs and flour.";

    [Test]
    public async Task A_new_recipe_links_a_step_to_a_line_named_by_a_ref_in_the_same_request()
    {
        await using var system = await AccountsAndHouseholds.StartAsync();
        var sam = await SignedUpAccount.RegisterAsync(system, "sam@example.com", "Sam");

        var created = await system.Send<Result<Recipe>>(
            new CreateRecipe(
                sam.Caller,
                "Pancakes",
                [new IngredientGroupDraft(null, [Line("2 eggs", "eggs"), Line("flour", "flour")])],
                [
                    new StepGroupDraft(
                        null,
                        [new(Whisk, null, [ByRef("flour", 19, 5), ByRef("eggs", 10, 4)])]
                    ),
                ]
            )
        );

        var read = (
            await system.Send<Result<Recipe>>(new GetRecipe(sam.Caller, created.Value.Id))
        ).Value;
        var eggs = read.IngredientGroups[0].Lines[0];
        var flour = read.IngredientGroups[0].Lines[1];
        var step = read.StepGroups[0].Steps[0];
        await Assert.That(step.Text).IsEqualTo(Whisk);
        await Assert
            .That(step.Links)
            .IsEquivalentTo([
                new IngredientLink(eggs.Id, 10, 4),
                new IngredientLink(flour.Id, 19, 5),
            ]);
        await Assert.That(step.Links[0].Start).IsLessThan(step.Links[1].Start);
    }

    [Test]
    public async Task An_update_links_a_step_to_an_existing_line_by_its_id_and_keeps_the_text()
    {
        await using var system = await AccountsAndHouseholds.StartAsync();
        var sam = await SignedUpAccount.RegisterAsync(system, "sam@example.com", "Sam");
        var made = await CreatePancakes(system, sam);
        var eggs = made.IngredientGroups[0].Lines[0];

        var updated = await SaveStep(system, sam, made, [new StepLinkDraft(eggs.Id, null, 10, 4)]);

        var step = updated.Value.StepGroups[0].Steps[0];
        await Assert.That(step.Id).IsEqualTo(made.StepGroups[0].Steps[0].Id);
        await Assert.That(step.Text).IsEqualTo(Whisk);
        await Assert.That(step.Links).IsEquivalentTo([new IngredientLink(eggs.Id, 10, 4)]);
    }

    [Test]
    public async Task A_step_sent_with_no_links_has_none_and_keeps_its_text()
    {
        await using var system = await AccountsAndHouseholds.StartAsync();
        var sam = await SignedUpAccount.RegisterAsync(system, "sam@example.com", "Sam");
        var made = await CreatePancakes(system, sam);
        var linked = (
            await SaveStep(
                system,
                sam,
                made,
                [new StepLinkDraft(made.IngredientGroups[0].Lines[0].Id, null, 10, 4)]
            )
        ).Value;

        var cleared = await SaveStep(system, sam, linked, []);

        await Assert.That(cleared.Value.StepGroups[0].Steps[0].Links).IsEmpty();
        await Assert.That(cleared.Value.StepGroups[0].Steps[0].Text).IsEqualTo(Whisk);
    }

    [Test]
    public async Task A_link_to_a_line_of_another_recipe_is_refused_and_nothing_changes()
    {
        await using var system = await AccountsAndHouseholds.StartAsync();
        var sam = await SignedUpAccount.RegisterAsync(system, "sam@example.com", "Sam");
        var made = await CreatePancakes(system, sam);
        var other = await CreateWaffles(system, sam);
        var foreign = other.IngredientGroups[0].Lines[0].Id;

        var refused = await SaveStep(system, sam, made, [new StepLinkDraft(foreign, null, 10, 4)]);

        var read = (await system.Send<Result<Recipe>>(new GetRecipe(sam.Caller, made.Id))).Value;
        await Assert
            .That(((RecipeInvalid)refused.Errors.Single()).Field)
            .IsEqualTo("stepGroups[0].steps[0].links[0].lineId");
        await Assert.That(read.Version).IsEqualTo(1);
        await Assert.That(read.StepGroups[0].Steps[0].Links).IsEmpty();
    }

    [Test]
    public async Task A_link_to_a_line_of_another_household_is_refused()
    {
        await using var system = await AccountsAndHouseholds.StartAsync();
        var sam = await SignedUpAccount.RegisterAsync(system, "sam@example.com", "Sam");
        var alex = await SignedUpAccount.RegisterAsync(system, "alex@example.com", "Alex");
        var made = await CreatePancakes(system, sam);
        var theirs = await CreateWaffles(system, alex);

        var refused = await SaveStep(
            system,
            sam,
            made,
            [new StepLinkDraft(theirs.IngredientGroups[0].Lines[0].Id, null, 10, 4)]
        );

        await Assert
            .That(((RecipeInvalid)refused.Errors.Single()).Field)
            .IsEqualTo("stepGroups[0].steps[0].links[0].lineId");
    }

    [Test]
    public async Task An_update_that_removes_a_line_but_still_links_it_is_refused_not_silently_trimmed()
    {
        await using var system = await AccountsAndHouseholds.StartAsync();
        var sam = await SignedUpAccount.RegisterAsync(system, "sam@example.com", "Sam");
        var made = await CreatePancakes(system, sam);
        var batter = made.IngredientGroups[0];
        var linked = (
            await SaveStep(system, sam, made, [new StepLinkDraft(batter.Lines[0].Id, null, 10, 4)])
        ).Value;

        var refused = await Save(
            system,
            sam.Caller,
            linked,
            "Pancakes",
            [new IngredientGroupDraft("Batter", [Keep(batter.Lines[1])], batter.Id)]
        );

        await Assert
            .That(((RecipeInvalid)refused.Errors.Single()).Field)
            .IsEqualTo("stepGroups[0].steps[0].links[0].lineId");
    }

    [Test]
    public async Task Removing_a_line_and_its_link_together_keeps_the_step_text()
    {
        await using var system = await AccountsAndHouseholds.StartAsync();
        var sam = await SignedUpAccount.RegisterAsync(system, "sam@example.com", "Sam");
        var made = await CreatePancakes(system, sam);
        var batter = made.IngredientGroups[0];
        var linked = (
            await SaveStep(system, sam, made, [new StepLinkDraft(batter.Lines[0].Id, null, 10, 4)])
        ).Value;

        var saved = await Save(
            system,
            sam.Caller,
            linked,
            "Pancakes",
            [new IngredientGroupDraft("Batter", [Keep(batter.Lines[1])], batter.Id)],
            [
                new StepGroupDraft(
                    null,
                    [new(Whisk, linked.StepGroups[0].Steps[0].Id, [])],
                    linked.StepGroups[0].Id
                ),
            ]
        );

        var step = saved.Value.StepGroups[0].Steps[0];
        await Assert.That(step.Text).IsEqualTo(Whisk);
        await Assert.That(step.Links).IsEmpty();
    }

    [Test]
    [Arguments("both", "stepGroups[0].steps[0].links[0].lineId")]
    [Arguments("neither", "stepGroups[0].steps[0].links[0].lineId")]
    [Arguments("unknownRef", "stepGroups[0].steps[0].links[0].lineRef")]
    [Arguments("noStart", "stepGroups[0].steps[0].links[0].start")]
    [Arguments("noLength", "stepGroups[0].steps[0].links[0].length")]
    [Arguments("negativeStart", "stepGroups[0].steps[0].links[0].start")]
    [Arguments("pastTheEnd", "stepGroups[0].steps[0].links[0].start")]
    [Arguments("empty", "stepGroups[0].steps[0].links[0].length")]
    [Arguments("runsOver", "stepGroups[0].steps[0].links[0].length")]
    [Arguments("overlap", "stepGroups[0].steps[0].links[1].start")]
    public async Task A_link_that_is_not_well_formed_is_refused_naming_the_field(
        string kind,
        string field
    )
    {
        await using var system = await AccountsAndHouseholds.StartAsync();
        var sam = await SignedUpAccount.RegisterAsync(system, "sam@example.com", "Sam");
        var made = await CreatePancakes(system, sam);
        var eggs = made.IngredientGroups[0].Lines[0].Id;
        var flour = made.IngredientGroups[0].Lines[1].Id;
        StepLinkDraft[] links = kind switch
        {
            "both" => [new(eggs, "x", 10, 4)],
            "neither" => [new(null, null, 10, 4)],
            "unknownRef" => [new(null, "nope", 10, 4)],
            "noStart" => [new(eggs, null, null, 4)],
            "noLength" => [new(eggs, null, 10, null)],
            "negativeStart" => [new(eggs, null, -1, 4)],
            "pastTheEnd" => [new(eggs, null, Whisk.Length + 1, 1)],
            "empty" => [new(eggs, null, 10, 0)],
            "runsOver" => [new(eggs, null, Whisk.Length - 2, 3)],
            _ => [new(eggs, null, 10, 6), new(flour, null, 14, 4)],
        };

        var refused = await SaveStep(system, sam, made, links);

        await Assert.That(((RecipeInvalid)refused.Errors.Single()).Field).IsEqualTo(field);
    }

    [Test]
    public async Task A_ref_used_by_two_lines_is_refused()
    {
        await using var system = await AccountsAndHouseholds.StartAsync();
        var sam = await SignedUpAccount.RegisterAsync(system, "sam@example.com", "Sam");

        var refused = await system.Send<Result<Recipe>>(
            new CreateRecipe(
                sam.Caller,
                "Pancakes",
                [new IngredientGroupDraft(null, [Line("2 eggs", "x"), Line("flour", "x")])],
                []
            )
        );

        await Assert
            .That(((RecipeInvalid)refused.Errors.Single()).Field)
            .IsEqualTo("ingredientGroups[0].lines[1].ref");
    }

    [Test]
    public async Task Restoring_a_version_restores_its_links()
    {
        await using var system = await AccountsAndHouseholds.StartAsync();
        var sam = await SignedUpAccount.RegisterAsync(system, "sam@example.com", "Sam");
        var made = await CreatePancakes(system, sam);
        var eggs = made.IngredientGroups[0].Lines[0].Id;
        var linked = (
            await SaveStep(system, sam, made, [new StepLinkDraft(eggs, null, 10, 4)])
        ).Value;
        var cleared = (await SaveStep(system, sam, linked, [])).Value;

        var restored = await system.Send<Result<Recipe>>(
            new RestoreRecipeVersion(sam.Caller, made.Id, 2, cleared.Version)
        );

        await Assert
            .That(restored.Value.StepGroups[0].Steps[0].Links)
            .IsEquivalentTo([new IngredientLink(eggs, 10, 4)]);
    }

    [Test]
    public async Task Comparing_versions_reports_a_links_only_change_as_one_change_of_the_step()
    {
        await using var system = await AccountsAndHouseholds.StartAsync();
        var sam = await SignedUpAccount.RegisterAsync(system, "sam@example.com", "Sam");
        var made = await CreatePancakes(system, sam);
        var eggs = made.IngredientGroups[0].Lines[0].Id;
        await SaveStep(system, sam, made, [new StepLinkDraft(eggs, null, 10, 4)]);

        var compared = await system.Send<Result<IReadOnlyList<RecipeChange>>>(
            new CompareRecipeVersions(sam.Caller, made.Id, 1, 2)
        );

        var change = compared.Value.Single();
        await Assert.That(change).IsTypeOf<StepLinksChanged>();
        await Assert.That(((StepLinksChanged)change).Before.Links).IsEmpty();
        await Assert.That(((StepLinksChanged)change).After.Links).Count().IsEqualTo(1);
    }

    private static Task<Result<Recipe>> SaveStep(
        SpecSystem system,
        SignedUpAccount account,
        Recipe current,
        IReadOnlyList<StepLinkDraft> links
    ) =>
        Save(
            system,
            account.Caller,
            current,
            "Pancakes",
            null,
            [
                new StepGroupDraft(
                    null,
                    [new(Whisk, current.StepGroups[0].Steps[0].Id, links)],
                    current.StepGroups[0].Id
                ),
            ]
        );

    private static async Task<Recipe> CreatePancakes(SpecSystem system, SignedUpAccount account) =>
        (
            await system.Send<Result<Recipe>>(
                new CreateRecipe(
                    account.Caller,
                    "Pancakes",
                    [new IngredientGroupDraft("Batter", [Line("2 eggs"), Line("1 cup flour")])],
                    [new StepGroupDraft(null, [new(Whisk)])]
                )
            )
        ).Value;

    private static async Task<Recipe> CreateWaffles(SpecSystem system, SignedUpAccount account) =>
        (
            await system.Send<Result<Recipe>>(
                new CreateRecipe(
                    account.Caller,
                    "Waffles",
                    [new IngredientGroupDraft(null, [Line("1 cup batter")])],
                    [new StepGroupDraft(null, [new("Cook the batter.")])]
                )
            )
        ).Value;

    private static StepLinkDraft ByRef(string reference, int start, int length) =>
        new(null, reference, start, length);

    private static IngredientLineDraft Line(string text, string? reference = null) =>
        new(text, null, null, null, null, null, Ref: reference);
}
