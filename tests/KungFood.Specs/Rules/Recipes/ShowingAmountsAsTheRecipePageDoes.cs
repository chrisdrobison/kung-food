using KungFood.Domain.Foods;
using KungFood.Domain.Recipes;
using KungFood.Kitchen;

namespace KungFood.Specs.Rules.Recipes;

/// <summary>The maths is the Kitchen golden tables'; here is which of it each line gets.</summary>
public class ShowingAmountsAsTheRecipePageDoes
{
    private static Food CreateFood(string name, ScaleMode mode = ScaleMode.Linear) =>
        new(name, name, [], FoodCategory.BakingStaple, FoodAisle.BakingAndSweeteners)
        {
            ScaleMode = mode,
        };

    private static IngredientLine CreateLine(
        string food,
        Quantity? quantity,
        string? note = null,
        ScaleMode mode = ScaleMode.Linear
    ) =>
        new(Guid.NewGuid(), $"written {food}", quantity, food, note)
        {
            KnownFood = CreateFood(food, mode),
        };

    private static ShownIngredientLine ShowLine(
        IngredientLine line,
        string factor = "1",
        RecipeAmountView view = RecipeAmountView.Us
    ) =>
        RecipeAmounts
            .ShowIngredients(
                new Recipe(
                    Guid.NewGuid(),
                    "Cake",
                    [new IngredientGroup(Guid.NewGuid(), null, [line])],
                    [],
                    DateTimeOffset.UnixEpoch,
                    DateTimeOffset.UnixEpoch,
                    1
                ),
                IngredientLineParser.ParseAmount(factor)!.Value,
                view
            )
            .Single()
            .Lines.Single();

    [Test]
    public async Task A_food_counted_whole_scales_to_a_range_of_whole_ones()
    {
        var eggs = CreateLine(
            "eggs",
            Quantity.Exact(new Rational(3)),
            "beaten",
            ScaleMode.Discrete
        );

        var shown = ShowLine(eggs, "3/2");

        await Assert.That(shown.Amount).IsEqualTo("4 to 5");
        await Assert.That(shown.Label).IsEqualTo("eggs, beaten");
        await Assert.That(shown.Remark).IsEqualTo(IngredientRemark.None);
    }

    [Test]
    public async Task A_line_for_greasing_is_as_written_and_says_it_is_not_scaled()
    {
        var butter = CreateLine(
            "butter",
            Quantity.Exact(new Rational(1), Unit.Tablespoon),
            "for greasing"
        );

        var shown = ShowLine(butter, "2");

        await Assert.That(shown.Amount).IsEqualTo("1 tbsp");
        await Assert.That(shown.Remark).IsEqualTo(IngredientRemark.NotScaled);
    }

    [Test]
    public async Task A_food_that_grows_slower_than_the_recipe_says_to_taste_and_adjust()
    {
        var salt = CreateLine(
            "salt",
            Quantity.Exact(new Rational(1), Unit.Teaspoon),
            mode: ScaleMode.Sublinear
        );

        var shown = ShowLine(salt, "2");

        await Assert.That(shown.Amount).IsEqualTo("2 tsp");
        await Assert.That(shown.Remark).IsEqualTo(IngredientRemark.TasteAndAdjust);
    }

    [Test]
    [Arguments(RecipeAmountView.Metric, "475 mL", false)]
    [Arguments(RecipeAmountView.Grams, "~250 g", true)]
    [Arguments(RecipeAmountView.Ounces, "~9 oz", true)]
    public async Task Each_view_shows_its_own_units_and_marks_an_estimated_weight(
        RecipeAmountView view,
        string amount,
        bool estimate
    )
    {
        var flour = CreateLine("flour", Quantity.Exact(new Rational(2), Unit.Cup)) with
        {
            KnownFood = CreateFood("flour") with
            {
                Portions =
                [
                    new FoodPortion(
                        "cup",
                        null,
                        Rational.One,
                        new Rational(125),
                        PortionSource.Usda
                    ),
                ],
            },
        };

        var shown = ShowLine(flour, view: view);

        await Assert.That(shown.Amount).IsEqualTo(amount);
        await Assert.That(shown.Estimate).IsEqualTo(estimate);
    }

    [Test]
    public async Task A_line_with_no_quantity_or_no_food_has_no_amount_as_on_the_recipe_page()
    {
        var noQuantity = ShowLine(CreateLine("parsley", null, "chopped"), "2");
        var noFood = ShowLine(
            new IngredientLine(Guid.NewGuid(), "salt to taste", null, null, null),
            "2"
        );

        await Assert
            .That((noQuantity.Amount, noQuantity.Label))
            .IsEqualTo(("", "parsley, chopped"));
        await Assert.That((noFood.Amount, noFood.Label)).IsEqualTo(("", "salt to taste"));
    }

    [Test]
    [Arguments("2", "2×")]
    [Arguments("3/2", "1½×")]
    [Arguments("4/3", "about 1½× (4/3)")]
    [Arguments("23/15", "about 1½× (23/15)")]
    [Arguments("100/99", "about 1×")]
    public async Task The_factor_is_written_as_the_recipe_page_writes_it(
        string factor,
        string words
    )
    {
        var shown = RecipeAmounts.FormatFactor(IngredientLineParser.ParseAmount(factor)!.Value);

        await Assert.That(shown).IsEqualTo(words);
    }
}
