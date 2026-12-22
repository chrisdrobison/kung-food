using FluentResults;
using KungFood.Application.Recipes;
using KungFood.Domain.Households;
using KungFood.Domain.Recipes;
using KungFood.Integration.Tests.UseCases;

namespace KungFood.Integration.Tests.Recipes;

public class UpdatingRecipes
{
    [ClassDataSource<UseCaseSystem>(Shared = SharedType.PerTestSession)]
    public required UseCaseSystem App { get; init; }

    [Test]
    public async Task A_new_line_gets_an_id_and_the_title_and_structure_are_replaced()
    {
        var sam = await App.CreateHouseholdAsync();
        var made = await CreatePancakes(sam);
        var batter = made.IngredientGroups[0];

        var updated = await App.Send<Result<Recipe>>(
            new UpdateRecipe(
                sam,
                made.Id,
                1,
                "  Fluffy pancakes ",
                [
                    new IngredientGroupInput(
                        "Batter",
                        [
                            ToDraft(batter.Lines[0]),
                            new IngredientLineInput(
                                "1-2 tbsp sugar",
                                1,
                                1,
                                "tbsp",
                                "sugar",
                                null,
                                2,
                                1
                            ),
                        ],
                        batter.Id
                    ),
                ],
                []
            )
        );

        var lines = updated.Value.IngredientGroups.Single().Lines;
        await Assert.That(updated.Value.Title).IsEqualTo("Fluffy pancakes");
        await Assert.That(lines[0].Id).IsEqualTo(batter.Lines[0].Id);
        await Assert.That(lines[1].Id).IsNotEqualTo(Guid.Empty);
        await Assert.That(lines[1].Id).IsNotEqualTo(batter.Lines[1].Id);
        await Assert.That(lines[1].Text).IsEqualTo("1-2 tbsp sugar");
        await Assert.That(lines[1].Quantity!.Hi).IsEqualTo(new KungFood.Kitchen.Rational(2));
    }

    [Test]
    public async Task An_id_that_is_not_the_recipes_or_is_used_twice_is_refused_naming_the_field()
    {
        var sam = await App.CreateHouseholdAsync();
        var made = await CreatePancakes(sam);
        var other = await App.Send<Result<Recipe>>(
            new CreateRecipe(
                sam,
                "Other",
                [new IngredientGroupInput(null, [CreateLine("flour")])],
                [new StepGroupInput(null, [new("Stir.")])]
            )
        );
        var foreignLine = other.Value.IngredientGroups[0].Lines[0].Id;
        var eggs = made.IngredientGroups[0].Lines[0];
        var groupId = made.IngredientGroups[0].Id;

        var foreign = await GetRefusalAsync(
            sam,
            made,
            [new IngredientGroupInput(null, [CreateLine("flour") with { Id = foreignLine }])],
            []
        );
        var duplicateLine = await GetRefusalAsync(
            sam,
            made,
            [new IngredientGroupInput(null, [ToDraft(eggs), ToDraft(eggs)], groupId)],
            []
        );
        var duplicateGroup = await GetRefusalAsync(
            sam,
            made,
            [
                new IngredientGroupInput(null, [], groupId),
                new IngredientGroupInput(null, [], groupId),
            ],
            []
        );
        var lineIdOnAGroup = await GetRefusalAsync(
            sam,
            made,
            [new IngredientGroupInput(null, [], eggs.Id)],
            []
        );
        var foreignStep = await GetRefusalAsync(
            sam,
            made,
            [],
            [new StepGroupInput(null, [new("x", other.Value.StepGroups[0].Steps[0].Id)])]
        );

        await Assert.That(foreign).IsEqualTo("ingredientGroups[0].lines[0].id");
        await Assert.That(duplicateLine).IsEqualTo("ingredientGroups[0].lines[1].id");
        await Assert.That(duplicateGroup).IsEqualTo("ingredientGroups[1].id");
        await Assert.That(lineIdOnAGroup).IsEqualTo("ingredientGroups[0].id");
        await Assert.That(foreignStep).IsEqualTo("stepGroups[0].steps[0].id");
    }

    [Test]
    public async Task Reordered_step_groups_read_back_in_the_new_order_and_an_update_without_step_groups_leaves_none()
    {
        var sam = await App.CreateHouseholdAsync();
        var made = await CreatePancakes(sam);

        var reordered = await App.Send<Result<Recipe>>(
            new UpdateRecipe(
                sam,
                made.Id,
                1,
                "Pancakes",
                [.. made.IngredientGroups.Select(ToDraft)],
                [.. made.StepGroups.AsEnumerable().Reverse().Select(ToDraft)]
            )
        );
        var cleared = await App.Send<Result<Recipe>>(
            new UpdateRecipe(sam, made.Id, 2, "Pancakes", [], [])
        );

        var read = (await App.Send<Result<Recipe>>(new GetRecipe(sam, made.Id))).Value;
        await Assert
            .That(reordered.Value.StepGroups.Select(g => g.Name!))
            .IsEquivalentTo(["Cook", "Mix"], TUnit.Assertions.Enums.CollectionOrdering.Matching);
        await Assert.That(cleared.IsSuccess).IsTrue();
        await Assert.That(read.StepGroups).IsEmpty();
    }

    private async Task<Recipe> CreatePancakes(Caller account) =>
        (
            await App.Send<Result<Recipe>>(
                new CreateRecipe(
                    account,
                    "Pancakes",
                    [
                        new IngredientGroupInput(
                            "Batter",
                            [CreateLine("2 eggs"), CreateLine("1 cup milk")]
                        ),
                        new IngredientGroupInput("Topping", [CreateLine("syrup")]),
                    ],
                    [
                        new StepGroupInput("Mix", [new("Whisk the eggs.")]),
                        new StepGroupInput("Cook", [new("Heat the pan.")]),
                    ]
                )
            )
        ).Value;

    private async Task<string> GetRefusalAsync(
        Caller account,
        Recipe recipe,
        IReadOnlyList<IngredientGroupInput> ingredients,
        IReadOnlyList<StepGroupInput> steps
    )
    {
        var refused = await App.Send<Result<Recipe>>(
            new UpdateRecipe(account, recipe.Id, 1, "Title", ingredients, steps)
        );
        return ((RecipeInvalid)refused.Errors.Single()).Field;
    }

    private IngredientGroupInput ToDraft(IngredientGroup group) =>
        new(group.Name, [.. group.Lines.Select(ToDraft)], group.Id);

    private StepGroupInput ToDraft(StepGroup group) =>
        new(
            group.Name,
            [
                .. group.Steps.Select(s => new StepInput(
                    s.Text,
                    s.Id,
                    [.. s.Links.Select(l => new StepLinkInput(l.LineId, null, l.Start, l.Length))]
                )),
            ],
            group.Id
        );

    private IngredientLineInput ToDraft(IngredientLine line) =>
        new(line.Text, null, null, null, line.Food, line.Note, Id: line.Id);

    private IngredientLineInput CreateLine(string text) => new(text, null, null, null, null, null);
}
