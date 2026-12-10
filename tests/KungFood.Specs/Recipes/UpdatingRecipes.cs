using FluentResults;
using KungFood.Application.Recipes;
using KungFood.Domain.Recipes;
using KungFood.Specs.Eaters;
using KungFood.Specs.Households;

namespace KungFood.Specs.Recipes;

public class UpdatingRecipes
{
    [Test]
    public async Task A_line_moved_to_another_group_keeps_its_id()
    {
        await using var system = await AccountsAndHouseholds.StartAsync();
        var sam = await SignedUpAccount.RegisterAsync(system, "sam@example.com", "Sam");
        var made = await CreatePancakes(system, sam);
        var eggs = made.IngredientGroups[0].Lines[0];
        var milk = made.IngredientGroups[0].Lines[1];
        var syrup = made.IngredientGroups[1].Lines[0];

        var updated = await system.Send<Result<Recipe>>(
            new UpdateRecipe(
                sam.Caller,
                made.Id,
                1,
                "Pancakes",
                [
                    new IngredientGroupDraft(
                        "Batter",
                        [Keep(milk), Keep(syrup)],
                        made.IngredientGroups[0].Id
                    ),
                    new IngredientGroupDraft("Topping", [Keep(eggs)], made.IngredientGroups[1].Id),
                ],
                []
            )
        );

        var read = (await system.Send<Result<Recipe>>(new GetRecipe(sam.Caller, made.Id))).Value;
        await Assert.That(updated.IsSuccess).IsTrue();
        await Assert
            .That(read.IngredientGroups.Select(g => g.Id))
            .IsEquivalentTo(made.IngredientGroups.Select(g => g.Id));
        await Assert
            .That(read.IngredientGroups.Select(g => string.Join(",", g.Lines.Select(l => l.Id))))
            .IsEquivalentTo([$"{milk.Id},{syrup.Id}", $"{eggs.Id}"]);
        await Assert.That(read.Version).IsEqualTo(2);
    }

    [Test]
    public async Task Reordered_groups_read_back_in_the_new_order()
    {
        await using var system = await AccountsAndHouseholds.StartAsync();
        var sam = await SignedUpAccount.RegisterAsync(system, "sam@example.com", "Sam");
        var made = await CreatePancakes(system, sam);

        await system.Send<Result<Recipe>>(
            new UpdateRecipe(
                sam.Caller,
                made.Id,
                1,
                "Pancakes",
                [.. made.IngredientGroups.AsEnumerable().Reverse().Select(Keep)],
                [.. made.StepGroups.AsEnumerable().Reverse().Select(Keep)]
            )
        );

        var read = (await system.Send<Result<Recipe>>(new GetRecipe(sam.Caller, made.Id))).Value;
        await Assert
            .That(string.Join("|", read.IngredientGroups.Select(g => g.Name)))
            .IsEqualTo("Topping|Batter");
        await Assert
            .That(string.Join("|", read.StepGroups.Select(g => g.Name)))
            .IsEqualTo("Cook|Mix");
        await Assert
            .That(string.Join("|", read.StepGroups.SelectMany(g => g.Steps.Select(s => s.Text))))
            .IsEqualTo("Heat the pan.|Whisk the eggs.");
    }

    [Test]
    public async Task A_line_the_update_leaves_out_is_gone()
    {
        await using var system = await AccountsAndHouseholds.StartAsync();
        var sam = await SignedUpAccount.RegisterAsync(system, "sam@example.com", "Sam");
        var made = await CreatePancakes(system, sam);
        var batter = made.IngredientGroups[0];

        await system.Send<Result<Recipe>>(
            new UpdateRecipe(
                sam.Caller,
                made.Id,
                1,
                "Pancakes",
                [new IngredientGroupDraft("Batter", [Keep(batter.Lines[0])], batter.Id)],
                []
            )
        );

        var read = (await system.Send<Result<Recipe>>(new GetRecipe(sam.Caller, made.Id))).Value;
        await Assert.That(read.IngredientGroups.Single().Name).IsEqualTo("Batter");
        await Assert
            .That(read.IngredientGroups.Single().Lines.Select(l => l.Text))
            .IsEquivalentTo(["2 eggs"]);
        await Assert.That(read.StepGroups).IsEmpty();
    }

    [Test]
    public async Task A_new_line_gets_an_id_and_the_title_and_structure_are_replaced()
    {
        await using var system = await AccountsAndHouseholds.StartAsync();
        var sam = await SignedUpAccount.RegisterAsync(system, "sam@example.com", "Sam");
        var made = await CreatePancakes(system, sam);
        var batter = made.IngredientGroups[0];

        var updated = await system.Send<Result<Recipe>>(
            new UpdateRecipe(
                sam.Caller,
                made.Id,
                1,
                "  Fluffy pancakes ",
                [
                    new IngredientGroupDraft(
                        "Batter",
                        [
                            Keep(batter.Lines[0]),
                            new IngredientLineDraft(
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
        await using var system = await AccountsAndHouseholds.StartAsync();
        var sam = await SignedUpAccount.RegisterAsync(system, "sam@example.com", "Sam");
        var made = await CreatePancakes(system, sam);
        var other = await system.Send<Result<Recipe>>(
            new CreateRecipe(
                sam.Caller,
                "Other",
                [new IngredientGroupDraft(null, [Line("flour")])],
                [new StepGroupDraft(null, [new("Stir.")])]
            )
        );
        var foreignLine = other.Value.IngredientGroups[0].Lines[0].Id;
        var eggs = made.IngredientGroups[0].Lines[0];
        var groupId = made.IngredientGroups[0].Id;

        var foreign = await Refusal(
            system,
            sam,
            made,
            [new IngredientGroupDraft(null, [Line("flour") with { Id = foreignLine }])],
            []
        );
        var duplicateLine = await Refusal(
            system,
            sam,
            made,
            [new IngredientGroupDraft(null, [Keep(eggs), Keep(eggs)], groupId)],
            []
        );
        var duplicateGroup = await Refusal(
            system,
            sam,
            made,
            [
                new IngredientGroupDraft(null, [], groupId),
                new IngredientGroupDraft(null, [], groupId),
            ],
            []
        );
        var lineIdOnAGroup = await Refusal(
            system,
            sam,
            made,
            [new IngredientGroupDraft(null, [], eggs.Id)],
            []
        );
        var foreignStep = await Refusal(
            system,
            sam,
            made,
            [],
            [new StepGroupDraft(null, [new("x", other.Value.StepGroups[0].Steps[0].Id)])]
        );

        await Assert.That(foreign).IsEqualTo("ingredientGroups[0].lines[0].id");
        await Assert.That(duplicateLine).IsEqualTo("ingredientGroups[0].lines[1].id");
        await Assert.That(duplicateGroup).IsEqualTo("ingredientGroups[1].id");
        await Assert.That(lineIdOnAGroup).IsEqualTo("ingredientGroups[0].id");
        await Assert.That(foreignStep).IsEqualTo("stepGroups[0].steps[0].id");
    }

    [Test]
    public async Task An_update_with_no_title_is_refused_and_nothing_changes()
    {
        await using var system = await AccountsAndHouseholds.StartAsync();
        var sam = await SignedUpAccount.RegisterAsync(system, "sam@example.com", "Sam");
        var made = await CreatePancakes(system, sam);

        var refused = await system.Send<Result<Recipe>>(
            new UpdateRecipe(sam.Caller, made.Id, 1, " ", [], [])
        );

        var read = (await system.Send<Result<Recipe>>(new GetRecipe(sam.Caller, made.Id))).Value;
        await Assert.That(((RecipeInvalid)refused.Errors.Single()).Field).IsEqualTo("title");
        await Assert.That(RecipeShape.Of(read)).IsEqualTo(RecipeShape.Of(made));
    }

    [Test]
    public async Task An_update_without_a_version_is_refused_naming_the_field()
    {
        await using var system = await AccountsAndHouseholds.StartAsync();
        var sam = await SignedUpAccount.RegisterAsync(system, "sam@example.com", "Sam");
        var made = await CreatePancakes(system, sam);

        var refused = await system.Send<Result<Recipe>>(
            new UpdateRecipe(sam.Caller, made.Id, null, "Pancakes", [], [])
        );

        await Assert.That(((RecipeInvalid)refused.Errors.Single()).Field).IsEqualTo("version");
    }

    [Test]
    public async Task Another_household_or_a_missing_recipe_is_no_such_recipe_and_nothing_changes()
    {
        await using var system = await AccountsAndHouseholds.StartAsync();
        var sam = await SignedUpAccount.RegisterAsync(system, "sam@example.com", "Sam");
        var alex = await SignedUpAccount.RegisterAsync(system, "alex@example.com", "Alex");
        var made = await CreatePancakes(system, sam);

        var asAlex = await system.Send<Result<Recipe>>(
            new UpdateRecipe(alex.Caller, made.Id, 1, "Mine now", [], [])
        );
        var missing = await system.Send<Result<Recipe>>(
            new UpdateRecipe(sam.Caller, Guid.NewGuid(), 1, "Nothing", [], [])
        );

        var read = (await system.Send<Result<Recipe>>(new GetRecipe(sam.Caller, made.Id))).Value;
        await Assert.That(asAlex.HasError<NoSuchRecipe>()).IsTrue();
        await Assert.That(missing.HasError<NoSuchRecipe>()).IsTrue();
        await Assert.That(RecipeShape.Of(read)).IsEqualTo(RecipeShape.Of(made));
    }

    [Test]
    public async Task A_stale_version_is_refused_and_nothing_changes()
    {
        await using var system = await AccountsAndHouseholds.StartAsync();
        var sam = await SignedUpAccount.RegisterAsync(system, "sam@example.com", "Sam");
        var made = await CreatePancakes(system, sam);
        var first = await system.Send<Result<Recipe>>(
            new UpdateRecipe(sam.Caller, made.Id, 1, "Pancakes v2", [], [])
        );

        var second = await system.Send<Result<Recipe>>(
            new UpdateRecipe(sam.Caller, made.Id, 1, "Pancakes v2 too", [], [])
        );

        var read = (await system.Send<Result<Recipe>>(new GetRecipe(sam.Caller, made.Id))).Value;
        await Assert.That(first.Value.Version).IsEqualTo(2);
        await Assert.That(second.HasError<RecipeChanged>()).IsTrue();
        await Assert.That(read.Title).IsEqualTo("Pancakes v2");
        await Assert.That(read.Version).IsEqualTo(2);
    }

    private static async Task<Recipe> CreatePancakes(SpecSystem system, SignedUpAccount account) =>
        (
            await system.Send<Result<Recipe>>(
                new CreateRecipe(
                    account.Caller,
                    "Pancakes",
                    [
                        new IngredientGroupDraft("Batter", [Line("2 eggs"), Line("1 cup milk")]),
                        new IngredientGroupDraft("Topping", [Line("syrup")]),
                    ],
                    [
                        new StepGroupDraft("Mix", [new("Whisk the eggs.")]),
                        new StepGroupDraft("Cook", [new("Heat the pan.")]),
                    ]
                )
            )
        ).Value;

    private static async Task<string> Refusal(
        SpecSystem system,
        SignedUpAccount account,
        Recipe recipe,
        IReadOnlyList<IngredientGroupDraft> ingredients,
        IReadOnlyList<StepGroupDraft> steps
    )
    {
        var refused = await system.Send<Result<Recipe>>(
            new UpdateRecipe(account.Caller, recipe.Id, 1, "Title", ingredients, steps)
        );
        return ((RecipeInvalid)refused.Errors.Single()).Field;
    }

    private static IngredientGroupDraft Keep(IngredientGroup group) =>
        new(group.Name, [.. group.Lines.Select(Keep)], group.Id);

    private static StepGroupDraft Keep(StepGroup group) =>
        new(
            group.Name,
            [
                .. group.Steps.Select(s => new StepDraft(
                    s.Text,
                    s.Id,
                    [.. s.Links.Select(l => new StepLinkDraft(l.LineId, null, l.Start, l.Length))]
                )),
            ],
            group.Id
        );

    private static IngredientLineDraft Keep(IngredientLine line) =>
        new(line.Text, null, null, null, line.Food, line.Note, Id: line.Id);

    private static IngredientLineDraft Line(string text) => new(text, null, null, null, null, null);
}
