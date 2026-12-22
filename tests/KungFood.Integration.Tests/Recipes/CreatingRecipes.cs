using FluentResults;
using KungFood.Application.Recipes;
using KungFood.Domain.Households;
using KungFood.Domain.Recipes;
using KungFood.Integration.Tests.UseCases;
using KungFood.Kitchen;

namespace KungFood.Integration.Tests.Recipes;

public class CreatingRecipes
{
    [ClassDataSource<UseCaseSystem>(Shared = SharedType.PerTestSession)]
    public required UseCaseSystem App { get; init; }

    [Test]
    public async Task A_line_with_only_its_text_has_no_structure()
    {
        var sam = await App.CreateHouseholdAsync();

        var created = await App.Send<Result<Recipe>>(
            new CreateRecipe(
                sam,
                "Salad",
                [new IngredientGroupInput(null, [CreateLine("a handful of leaves")])],
                []
            )
        );

        var line = created.Value.IngredientGroups.Single().Lines.Single();
        await Assert.That(line.Quantity).IsNull();
        await Assert.That(line.Food).IsNull();
        await Assert.That(line.Note).IsNull();
    }

    [Test]
    [Arguments(null)]
    [Arguments("")]
    [Arguments("   ")]
    public async Task A_recipe_with_no_title_is_refused_naming_the_field(string? title)
    {
        var sam = await App.CreateHouseholdAsync();

        var refused = await App.Send<Result<Recipe>>(new CreateRecipe(sam, title, [], []));
        var listed = (
            await App.Send<Result<IReadOnlyList<RecipeListing>>>(new ListRecipes(sam))
        ).Value;

        await Assert.That(refused.Errors.Single()).IsTypeOf<RecipeInvalid>();
        await Assert.That(((RecipeInvalid)refused.Errors.Single()).Field).IsEqualTo("title");
        await Assert.That(listed).IsEmpty();
    }

    [Test]
    public async Task A_part_that_is_not_valid_is_refused_naming_where_it_is()
    {
        var sam = await App.CreateHouseholdAsync();

        var blankLine = await GetRefusalAsync(sam, [CreateGroup(CreateLine(" "))], []);
        var badUnit = await GetRefusalAsync(
            sam,
            [
                CreateGroup(
                    CreateLine("x"),
                    new IngredientLineInput("1 pinch salt", 1, 1, "pinch", null, null)
                ),
            ],
            []
        );
        var unitWithoutAmount = await GetRefusalAsync(
            sam,
            [CreateGroup(new IngredientLineInput("cups", null, null, "cup", null, null))],
            []
        );
        var zeroDenominator = await GetRefusalAsync(
            sam,
            [CreateGroup(new IngredientLineInput("x", 1, 0, null, null, null))],
            []
        );
        var halfAQuantity = await GetRefusalAsync(
            sam,
            [CreateGroup(new IngredientLineInput("x", 1, null, null, null, null))],
            []
        );
        var blankStep = await GetRefusalAsync(
            sam,
            [],
            [
                new StepGroupInput(null, [new("Fine."), new("Fine.")]),
                new StepGroupInput(null, [new("Fine."), new(null)]),
            ]
        );
        var longTitle = await App.Send<Result<Recipe>>(
            new CreateRecipe(sam, new string('t', RecipeRules.TitleMaxLength + 1), [], [])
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
    public async Task A_range_with_a_bad_upper_bound_is_refused_naming_the_field()
    {
        var sam = await App.CreateHouseholdAsync();

        var below = await GetRefusalAsync(
            sam,
            [CreateGroup(new IngredientLineInput("x", 2, 1, "cup", null, null, 1, 1))],
            []
        );
        var withoutLower = await GetRefusalAsync(
            sam,
            [CreateGroup(new IngredientLineInput("x", null, null, null, null, null, 2, 1))],
            []
        );
        var halfBound = await GetRefusalAsync(
            sam,
            [CreateGroup(new IngredientLineInput("x", 1, 1, null, null, null, 2, null))],
            []
        );

        await Assert.That(below).IsEqualTo("ingredientGroups[0].lines[0].quantityTo");
        await Assert.That(withoutLower).IsEqualTo("ingredientGroups[0].lines[0].quantityTo");
        await Assert.That(halfBound).IsEqualTo("ingredientGroups[0].lines[0].quantityTo");
    }

    [Test]
    public async Task Recipes_are_listed_by_title()
    {
        var sam = await App.CreateHouseholdAsync();
        await App.Send<Result<Recipe>>(new CreateRecipe(sam, "Waffles", [], []));
        await App.Send<Result<Recipe>>(new CreateRecipe(sam, "apple pie", [], []));

        var listed = (
            await App.Send<Result<IReadOnlyList<RecipeListing>>>(new ListRecipes(sam))
        ).Value;

        await Assert
            .That(string.Join("|", listed.Select(r => r.Title)))
            .IsEqualTo("apple pie|Waffles");
    }

    private async Task<string> GetRefusalAsync(
        Caller account,
        IReadOnlyList<IngredientGroupInput> ingredients,
        IReadOnlyList<StepGroupInput> steps
    )
    {
        var refused = await App.Send<Result<Recipe>>(
            new CreateRecipe(account, "Title", ingredients, steps)
        );
        return ((RecipeInvalid)refused.Errors.Single()).Field;
    }

    private IngredientGroupInput CreateGroup(params IngredientLineInput[] lines) =>
        new(null, lines);

    private IngredientLineInput CreateLine(string text) => new(text, null, null, null, null, null);
}
