using FluentResults;
using KungFood.Application.Recipes;
using KungFood.Domain.Recipes;
using KungFood.Kitchen;
using KungFood.Specs.Eaters;
using KungFood.Specs.Households;

namespace KungFood.Specs.Recipes;

public class CreatingRecipes
{
    [Test]
    public async Task A_recipe_reads_back_with_the_same_groups_lines_and_steps_in_order()
    {
        await using var system = await AccountsAndHouseholds.StartAsync();
        var sam = await SignedUpAccount.RegisterAsync(system, "sam@example.com", "Sam");
        var command = new CreateRecipe(
            sam.Caller,
            "Pancakes",
            [
                new IngredientGroupDraft("Batter", [Line("2 eggs"), Line("1 cup milk")]),
                new IngredientGroupDraft("Topping", [Line("syrup"), Line("butter")]),
            ],
            [
                new StepGroupDraft("Mix", [new("Whisk the eggs."), new("Add the milk.")]),
                new StepGroupDraft("Cook", [new("Heat the pan."), new("Pour and flip.")]),
            ]
        );

        var created = await system.Send<Result<Recipe>>(command);
        var read = await system.Send<Result<Recipe>>(new GetRecipe(sam.Caller, created.Value.Id));

        var recipe = read.Value;
        await Assert.That(recipe.Title).IsEqualTo("Pancakes");
        await Assert
            .That(string.Join("|", recipe.IngredientGroups.Select(g => g.Name)))
            .IsEqualTo("Batter|Topping");
        await Assert
            .That(
                string.Join(
                    "|",
                    recipe.IngredientGroups.SelectMany(g => g.Lines.Select(l => l.Text))
                )
            )
            .IsEqualTo("2 eggs|1 cup milk|syrup|butter");
        await Assert
            .That(string.Join("|", recipe.StepGroups.Select(g => g.Name)))
            .IsEqualTo("Mix|Cook");
        await Assert
            .That(string.Join("|", recipe.StepGroups.SelectMany(g => g.Steps.Select(s => s.Text))))
            .IsEqualTo("Whisk the eggs.|Add the milk.|Heat the pan.|Pour and flip.");
    }

    [Test]
    public async Task A_line_keeps_its_original_text_beside_its_structured_parts()
    {
        await using var system = await AccountsAndHouseholds.StartAsync();
        var sam = await SignedUpAccount.RegisterAsync(system, "sam@example.com", "Sam");
        var line = new IngredientLineDraft(
            "1 1/2 cups flour, sifted",
            3,
            2,
            "cup",
            "flour",
            "sifted"
        );

        var created = await system.Send<Result<Recipe>>(
            new CreateRecipe(sam.Caller, "Bread", [new IngredientGroupDraft(null, [line])], [])
        );

        var read = (await system.Send<Result<Recipe>>(new GetRecipe(sam.Caller, created.Value.Id)))
            .Value.IngredientGroups.Single()
            .Lines.Single();
        await Assert.That(read.Text).IsEqualTo("1 1/2 cups flour, sifted");
        await Assert.That(read.Quantity!.Lo).IsEqualTo(new Rational(3, 2));
        await Assert.That(read.Quantity.Unit).IsEqualTo(Unit.Cup);
        await Assert.That(read.Food).IsEqualTo("flour");
        await Assert.That(read.Note).IsEqualTo("sifted");
    }

    [Test]
    public async Task A_line_with_only_its_text_has_no_structure()
    {
        await using var system = await AccountsAndHouseholds.StartAsync();
        var sam = await SignedUpAccount.RegisterAsync(system, "sam@example.com", "Sam");

        var created = await system.Send<Result<Recipe>>(
            new CreateRecipe(
                sam.Caller,
                "Salad",
                [new IngredientGroupDraft(null, [Line("a handful of leaves")])],
                []
            )
        );

        var line = created.Value.IngredientGroups.Single().Lines.Single();
        await Assert.That(line.Quantity).IsNull();
        await Assert.That(line.Food).IsNull();
        await Assert.That(line.Note).IsNull();
    }

    [Test]
    public async Task A_quantity_of_one_third_is_exactly_one_third()
    {
        await using var system = await AccountsAndHouseholds.StartAsync();
        var sam = await SignedUpAccount.RegisterAsync(system, "sam@example.com", "Sam");

        var created = await system.Send<Result<Recipe>>(
            new CreateRecipe(
                sam.Caller,
                "Dressing",
                [
                    new IngredientGroupDraft(
                        null,
                        [new IngredientLineDraft("1/3 cup oil", 1, 3, "cup", "oil", null)]
                    ),
                ],
                []
            )
        );

        var quantity = created.Value.IngredientGroups.Single().Lines.Single().Quantity!;
        await Assert.That(quantity.Kind).IsEqualTo(QuantityKind.Exact);
        await Assert.That(quantity.Lo).IsEqualTo(new Rational(1, 3));
    }

    [Test]
    [Arguments(null)]
    [Arguments("")]
    [Arguments("   ")]
    public async Task A_recipe_with_no_title_is_refused_naming_the_field(string? title)
    {
        await using var system = await AccountsAndHouseholds.StartAsync();
        var sam = await SignedUpAccount.RegisterAsync(system, "sam@example.com", "Sam");

        var refused = await system.Send<Result<Recipe>>(
            new CreateRecipe(sam.Caller, title, [], [])
        );
        var listed = (
            await system.Send<Result<IReadOnlyList<RecipeListing>>>(new ListRecipes(sam.Caller))
        ).Value;

        await Assert.That(refused.Errors.Single()).IsTypeOf<RecipeInvalid>();
        await Assert.That(((RecipeInvalid)refused.Errors.Single()).Field).IsEqualTo("title");
        await Assert.That(listed).IsEmpty();
    }

    [Test]
    public async Task A_part_that_is_not_valid_is_refused_naming_where_it_is()
    {
        await using var system = await AccountsAndHouseholds.StartAsync();
        var sam = await SignedUpAccount.RegisterAsync(system, "sam@example.com", "Sam");

        var blankLine = await Refusal(system, sam, [Group(Line(" "))], []);
        var badUnit = await Refusal(
            system,
            sam,
            [Group(Line("x"), new IngredientLineDraft("1 pinch salt", 1, 1, "pinch", null, null))],
            []
        );
        var unitWithoutAmount = await Refusal(
            system,
            sam,
            [Group(new IngredientLineDraft("cups", null, null, "cup", null, null))],
            []
        );
        var zeroDenominator = await Refusal(
            system,
            sam,
            [Group(new IngredientLineDraft("x", 1, 0, null, null, null))],
            []
        );
        var halfAQuantity = await Refusal(
            system,
            sam,
            [Group(new IngredientLineDraft("x", 1, null, null, null, null))],
            []
        );
        var blankStep = await Refusal(
            system,
            sam,
            [],
            [
                new StepGroupDraft(null, [new("Fine."), new("Fine.")]),
                new StepGroupDraft(null, [new("Fine."), new(null)]),
            ]
        );
        var longTitle = await system.Send<Result<Recipe>>(
            new CreateRecipe(sam.Caller, new string('t', RecipeRules.TitleMaxLength + 1), [], [])
        );

        await Assert.That(blankLine).IsEqualTo("ingredientGroups[0].lines[0].text");
        await Assert.That(badUnit).IsEqualTo("ingredientGroups[0].lines[1].unit");
        await Assert.That(unitWithoutAmount).IsEqualTo("ingredientGroups[0].lines[0].unit");
        await Assert.That(zeroDenominator).IsEqualTo("ingredientGroups[0].lines[0].quantity");
        await Assert.That(halfAQuantity).IsEqualTo("ingredientGroups[0].lines[0].quantity");
        await Assert.That(blankStep).IsEqualTo("stepGroups[1].steps[1]");
        await Assert.That(((RecipeInvalid)longTitle.Errors.Single()).Field).IsEqualTo("title");
    }

    [Test]
    public async Task A_range_quantity_reads_back_as_exactly_that_range()
    {
        await using var system = await AccountsAndHouseholds.StartAsync();
        var sam = await SignedUpAccount.RegisterAsync(system, "sam@example.com", "Sam");

        var created = await system.Send<Result<Recipe>>(
            new CreateRecipe(
                sam.Caller,
                "Dressing",
                [
                    new IngredientGroupDraft(
                        null,
                        [
                            new IngredientLineDraft(
                                "1-2 tbsp olive oil",
                                1,
                                1,
                                "tbsp",
                                "olive oil",
                                null,
                                2,
                                1
                            ),
                            new IngredientLineDraft(
                                "2 tbsp vinegar",
                                2,
                                1,
                                "tbsp",
                                null,
                                null,
                                2,
                                1
                            ),
                        ]
                    ),
                ],
                []
            )
        );

        var read = (await system.Send<Result<Recipe>>(new GetRecipe(sam.Caller, created.Value.Id)))
            .Value.IngredientGroups.Single()
            .Lines;
        await Assert.That(read[0].Text).IsEqualTo("1-2 tbsp olive oil");
        await Assert.That(read[0].Quantity!.Kind).IsEqualTo(QuantityKind.Range);
        await Assert.That(read[0].Quantity!.Lo).IsEqualTo(new Rational(1));
        await Assert.That(read[0].Quantity!.Hi).IsEqualTo(new Rational(2));
        await Assert.That(read[0].Quantity!.Unit).IsEqualTo(Unit.Tablespoon);
        await Assert.That(read[1].Quantity!.Kind).IsEqualTo(QuantityKind.Range);
    }

    [Test]
    public async Task A_range_with_a_bad_upper_bound_is_refused_naming_the_field()
    {
        await using var system = await AccountsAndHouseholds.StartAsync();
        var sam = await SignedUpAccount.RegisterAsync(system, "sam@example.com", "Sam");

        var below = await Refusal(
            system,
            sam,
            [Group(new IngredientLineDraft("x", 2, 1, "cup", null, null, 1, 1))],
            []
        );
        var withoutLower = await Refusal(
            system,
            sam,
            [Group(new IngredientLineDraft("x", null, null, null, null, null, 2, 1))],
            []
        );
        var halfBound = await Refusal(
            system,
            sam,
            [Group(new IngredientLineDraft("x", 1, 1, null, null, null, 2, null))],
            []
        );

        await Assert.That(below).IsEqualTo("ingredientGroups[0].lines[0].quantityTo");
        await Assert.That(withoutLower).IsEqualTo("ingredientGroups[0].lines[0].quantityTo");
        await Assert.That(halfBound).IsEqualTo("ingredientGroups[0].lines[0].quantityTo");
    }

    [Test]
    public async Task Recipes_are_listed_by_title()
    {
        await using var system = await AccountsAndHouseholds.StartAsync();
        var sam = await SignedUpAccount.RegisterAsync(system, "sam@example.com", "Sam");
        await system.Send<Result<Recipe>>(new CreateRecipe(sam.Caller, "Waffles", [], []));
        await system.Send<Result<Recipe>>(new CreateRecipe(sam.Caller, "apple pie", [], []));

        var listed = (
            await system.Send<Result<IReadOnlyList<RecipeListing>>>(new ListRecipes(sam.Caller))
        ).Value;

        await Assert
            .That(string.Join("|", listed.Select(r => r.Title)))
            .IsEqualTo("apple pie|Waffles");
    }

    private static async Task<string> Refusal(
        SpecSystem system,
        SignedUpAccount account,
        IReadOnlyList<IngredientGroupDraft> ingredients,
        IReadOnlyList<StepGroupDraft> steps
    )
    {
        var refused = await system.Send<Result<Recipe>>(
            new CreateRecipe(account.Caller, "Title", ingredients, steps)
        );
        return ((RecipeInvalid)refused.Errors.Single()).Field;
    }

    private static IngredientGroupDraft Group(params IngredientLineDraft[] lines) =>
        new(null, lines);

    private static IngredientLineDraft Line(string text) => new(text, null, null, null, null, null);
}
