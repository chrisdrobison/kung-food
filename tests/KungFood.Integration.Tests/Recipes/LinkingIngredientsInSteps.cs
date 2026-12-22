using FluentResults;
using KungFood.Application.Recipes;
using KungFood.Domain.Households;
using KungFood.Domain.Recipes;
using KungFood.Integration.Tests.UseCases;
using static KungFood.Integration.Tests.Recipes.RecipeHistoryScenes;

namespace KungFood.Integration.Tests.Recipes;

public class LinkingIngredientsInSteps
{
    [ClassDataSource<UseCaseSystem>(Shared = SharedType.PerTestSession)]
    public required UseCaseSystem App { get; init; }

    private const string Whisk = "Whisk the eggs and flour.";

    [Test]
    public async Task A_step_sent_with_no_links_has_none_and_keeps_its_text()
    {
        var sam = await App.CreateHouseholdAsync();
        var made = await CreatePancakes(sam);
        var linked = (
            await SaveStep(
                sam,
                made,
                [new StepLinkInput(made.IngredientGroups[0].Lines[0].Id, null, 10, 4)]
            )
        ).Value;

        var cleared = await SaveStep(sam, linked, []);

        await Assert.That(cleared.Value.StepGroups[0].Steps[0].Links).IsEmpty();
        await Assert.That(cleared.Value.StepGroups[0].Steps[0].Text).IsEqualTo(Whisk);
    }

    [Test]
    public async Task A_link_to_a_line_of_another_household_is_refused()
    {
        var (sam, alex) = await App.CreateTwoHouseholdsAsync();
        var made = await CreatePancakes(sam);
        var theirs = await CreateWaffles(alex);

        var refused = await SaveStep(
            sam,
            made,
            [new StepLinkInput(theirs.IngredientGroups[0].Lines[0].Id, null, 10, 4)]
        );

        await Assert
            .That(((RecipeInvalid)refused.Errors.Single()).Field)
            .IsEqualTo("stepGroups[0].steps[0].links[0].lineId");
    }

    [Test]
    public async Task An_update_that_removes_a_line_but_still_links_it_is_refused_not_silently_trimmed()
    {
        var sam = await App.CreateHouseholdAsync();
        var made = await CreatePancakes(sam);
        var batter = made.IngredientGroups[0];
        var linked = (
            await SaveStep(sam, made, [new StepLinkInput(batter.Lines[0].Id, null, 10, 4)])
        ).Value;

        var refused = await Save(
            App,
            sam,
            linked,
            "Pancakes",
            [new IngredientGroupInput("Batter", [ToDraft(batter.Lines[1])], batter.Id)]
        );

        await Assert
            .That(((RecipeInvalid)refused.Errors.Single()).Field)
            .IsEqualTo("stepGroups[0].steps[0].links[0].lineId");
    }

    [Test]
    public async Task Removing_a_line_and_its_link_together_keeps_the_step_text()
    {
        var sam = await App.CreateHouseholdAsync();
        var made = await CreatePancakes(sam);
        var batter = made.IngredientGroups[0];
        var linked = (
            await SaveStep(sam, made, [new StepLinkInput(batter.Lines[0].Id, null, 10, 4)])
        ).Value;

        var saved = await Save(
            App,
            sam,
            linked,
            "Pancakes",
            [new IngredientGroupInput("Batter", [ToDraft(batter.Lines[1])], batter.Id)],
            [
                new StepGroupInput(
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
        var sam = await App.CreateHouseholdAsync();
        var made = await CreatePancakes(sam);
        var eggs = made.IngredientGroups[0].Lines[0].Id;
        var flour = made.IngredientGroups[0].Lines[1].Id;
        StepLinkInput[] links = kind switch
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

        var refused = await SaveStep(sam, made, links);

        await Assert.That(((RecipeInvalid)refused.Errors.Single()).Field).IsEqualTo(field);
    }

    [Test]
    public async Task A_ref_used_by_two_lines_is_refused()
    {
        var sam = await App.CreateHouseholdAsync();

        var refused = await App.Send<Result<Recipe>>(
            new CreateRecipe(
                sam,
                "Pancakes",
                [
                    new IngredientGroupInput(
                        null,
                        [CreateLine("2 eggs", "x"), CreateLine("flour", "x")]
                    ),
                ],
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
        var sam = await App.CreateHouseholdAsync();
        var made = await CreatePancakes(sam);
        var eggs = made.IngredientGroups[0].Lines[0].Id;
        var linked = (await SaveStep(sam, made, [new StepLinkInput(eggs, null, 10, 4)])).Value;
        var cleared = (await SaveStep(sam, linked, [])).Value;

        var restored = await App.Send<Result<Recipe>>(
            new RestoreRecipeVersion(sam, made.Id, 2, cleared.Version)
        );

        await Assert
            .That(restored.Value.StepGroups[0].Steps[0].Links)
            .IsEquivalentTo([new IngredientLink(eggs, 10, 4)]);
    }

    [Test]
    public async Task Two_links_sent_out_of_order_are_both_kept_in_the_order_of_their_text()
    {
        var sam = await App.CreateHouseholdAsync();
        var made = await CreatePancakes(sam);
        var eggs = made.IngredientGroups[0].Lines[0].Id;
        var flour = made.IngredientGroups[0].Lines[1].Id;

        var saved = await SaveStep(
            sam,
            made,
            [new StepLinkInput(flour, null, 19, 5), new StepLinkInput(eggs, null, 10, 4)]
        );

        await Assert
            .That(saved.Value.StepGroups[0].Steps[0].Links)
            .IsEquivalentTo(
                [new IngredientLink(eggs, 10, 4), new IngredientLink(flour, 19, 5)],
                TUnit.Assertions.Enums.CollectionOrdering.Matching
            );
    }

    private Task<Result<Recipe>> SaveStep(
        Caller account,
        Recipe current,
        IReadOnlyList<StepLinkInput> links
    ) =>
        Save(
            App,
            account,
            current,
            "Pancakes",
            null,
            [
                new StepGroupInput(
                    null,
                    [new(Whisk, current.StepGroups[0].Steps[0].Id, links)],
                    current.StepGroups[0].Id
                ),
            ]
        );

    private async Task<Recipe> CreatePancakes(Caller account) =>
        (
            await App.Send<Result<Recipe>>(
                new CreateRecipe(
                    account,
                    "Pancakes",
                    [
                        new IngredientGroupInput(
                            "Batter",
                            [CreateLine("2 eggs"), CreateLine("1 cup flour")]
                        ),
                    ],
                    [new StepGroupInput(null, [new(Whisk)])]
                )
            )
        ).Value;

    private async Task<Recipe> CreateWaffles(Caller account) =>
        (
            await App.Send<Result<Recipe>>(
                new CreateRecipe(
                    account,
                    "Waffles",
                    [new IngredientGroupInput(null, [CreateLine("1 cup batter")])],
                    [new StepGroupInput(null, [new("Cook the batter.")])]
                )
            )
        ).Value;

    private StepLinkInput CreateStepLink(string reference, int start, int length) =>
        new(null, reference, start, length);

    private IngredientLineInput CreateLine(string text, string? reference = null) =>
        new(text, null, null, null, null, null, Ref: reference);
}
