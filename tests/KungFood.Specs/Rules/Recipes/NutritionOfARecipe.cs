using KungFood.Domain.Foods;
using KungFood.Domain.Recipes;
using KungFood.Kitchen;

namespace KungFood.Specs.Rules.Recipes;

/// <summary>Which lines count towards nutrition and what the recipe divides by.</summary>
public class NutritionOfARecipe
{
    private static readonly FoodCatalogue Catalogue = new([
        new Food("flour", "Flour", [], FoodCategory.BakingStaple, FoodAisle.BakingAndSweeteners)
        {
            Nutrients = new FoodNutrients(Calories: 364, Fat: new Rational(49, 50), Sugars: 1),
        },
        new Food("egg", "Egg", [], FoodCategory.Egg, FoodAisle.DairyAndEggs)
        {
            Nutrients = new FoodNutrients(Calories: 143, Fat: new Rational(951, 100)),
            Unsized = "large",
            Portions = [new FoodPortion("large", null, 1, 50, PortionSource.Usda)],
        },
        new Food("garlic", "Garlic", [], FoodCategory.Vegetable, FoodAisle.Produce)
        {
            Nutrients = new FoodNutrients(Calories: 149),
            Portions = [new FoodPortion("clove", null, 1, 3, PortionSource.Usda)],
        },
        new Food("salt", "Salt", [], FoodCategory.Spice, FoodAisle.SpicesAndSeasonings)
        {
            Nutrients = new FoodNutrients(Calories: 0, Sodium: 38758),
        },
        new Food("water", "Water", [], FoodCategory.Beverage, FoodAisle.Beverages),
    ]);

    private static IngredientLine CreateLine(string text, Quantity? quantity, string food) =>
        new(Guid.NewGuid(), text, quantity, food, null);

    private static IngredientLine CreateFlourLine() =>
        CreateLine("200 g flour", Quantity.Exact(200, Unit.Gram), "flour");

    private static IngredientLine CreateEggLine() => CreateLine("2 eggs", Quantity.Exact(2), "egg");

    private static Recipe CreateRecipe(RecipeYield? yield, params IngredientLine[] lines) =>
        new Recipe(
            Guid.NewGuid(),
            "Test",
            [new IngredientGroup(Guid.NewGuid(), null, lines)],
            [],
            DateTimeOffset.UnixEpoch,
            DateTimeOffset.UnixEpoch,
            1
        )
        {
            Yield = yield,
        }.WithKnownFoods(Catalogue);

    private static NutrientTotal GetNutrientTotal(Recipe recipe, Nutrient nutrient) =>
        recipe.Nutrition!.Nutrients.Single(n => n.Nutrient == nutrient);

    [Test]
    public async Task A_recipe_serving_four_with_a_stated_weight_and_two_eggs_counts_both_per_serving()
    {
        var recipe = CreateRecipe(
            new RecipeYield(4, null, "servings"),
            CreateFlourLine(),
            CreateEggLine()
        );

        var nutrition = recipe.Nutrition!;

        await Assert.That(nutrition.Basis).IsEqualTo(NutritionBasis.Serving);
        await Assert.That(nutrition.Servings).IsEqualTo(new Rational(4));
        await Assert.That(nutrition.Counted).IsEqualTo(2);
        await Assert.That(nutrition.Lines).IsEqualTo(2);
        await Assert.That(nutrition.NotCounted).IsEmpty();
        await Assert
            .That(GetNutrientTotal(recipe, Nutrient.Calories).Amount)
            .IsEqualTo(new Rational(871, 4));
    }

    [Test]
    public async Task A_yield_with_no_amount_gives_the_whole_recipe()
    {
        var words = CreateRecipe(new RecipeYield(null, null, "a big pot"), CreateFlourLine());
        var none = CreateRecipe(null, CreateFlourLine());

        foreach (var recipe in new[] { words, none })
        {
            await Assert.That(recipe.Nutrition!.Basis).IsEqualTo(NutritionBasis.Recipe);
            await Assert.That(recipe.Nutrition.Servings).IsNull();
            await Assert
                .That(GetNutrientTotal(recipe, Nutrient.Calories).Amount)
                .IsEqualTo(new Rational(728));
        }
    }

    [Test]
    public async Task A_range_yield_divides_by_its_low_end()
    {
        var recipe = CreateRecipe(new RecipeYield(4, 6, "servings"), CreateFlourLine());

        await Assert.That(recipe.Nutrition!.Servings).IsEqualTo(new Rational(4));
        await Assert
            .That(GetNutrientTotal(recipe, Nutrient.Calories).Amount)
            .IsEqualTo(new Rational(182));
    }

    [Test]
    public async Task A_line_to_taste_and_a_line_of_a_food_with_no_nutrients_are_not_counted_and_listed()
    {
        var salt = CreateLine("salt to taste", Quantity.ToTaste(), "salt");
        var water = CreateLine("1 cup water", Quantity.Exact(1, Unit.Cup), "water");
        var unknown = CreateLine(
            "1 cup dragon scales",
            Quantity.Exact(1, Unit.Cup),
            "dragon scales"
        );
        var recipe = CreateRecipe(null, CreateFlourLine(), salt, water, unknown);

        var nutrition = recipe.Nutrition!;

        await Assert.That(nutrition.Counted).IsEqualTo(1);
        await Assert.That(nutrition.Lines).IsEqualTo(4);
        await Assert.That(nutrition.NotCounted).IsEquivalentTo([salt.Id, water.Id, unknown.Id]);
    }

    [Test]
    public async Task A_line_that_links_another_recipe_is_not_counted()
    {
        var linked = CreateFlourLine() with { SubRecipeId = Guid.NewGuid() };
        var recipe = CreateRecipe(null, linked, CreateEggLine());

        await Assert.That(recipe.Nutrition!.Counted).IsEqualTo(1);
        await Assert.That(recipe.Nutrition.NotCounted).IsEquivalentTo([linked.Id]);
    }

    [Test]
    public async Task A_nutrient_a_counted_food_has_no_value_for_is_partial_and_the_others_are_not()
    {
        var recipe = CreateRecipe(null, CreateFlourLine(), CreateEggLine());

        await Assert.That(GetNutrientTotal(recipe, Nutrient.Sugars).Partial).IsTrue();
        await Assert
            .That(GetNutrientTotal(recipe, Nutrient.Sugars).Amount)
            .IsEqualTo(new Rational(2));
        await Assert.That(GetNutrientTotal(recipe, Nutrient.Calories).Partial).IsFalse();
    }

    [Test]
    public async Task The_household_s_own_weight_is_used_for_a_line_by_volume()
    {
        var recipe = CreateRecipe(
                null,
                CreateLine("1 cup flour", Quantity.Exact(1, Unit.Cup), "flour")
            )
            .WithHouseholdWeights([new HouseholdFoodWeight("flour", "cup", null, 120)]);

        await Assert
            .That(GetNutrientTotal(recipe, Nutrient.Calories).Amount)
            .IsEqualTo(new Rational(2184, 5));
    }

    [Test]
    public async Task A_range_counts_at_its_low_end()
    {
        var recipe = CreateRecipe(
            null,
            CreateLine("2 to 3 cloves garlic", Quantity.Range(2, 3, null), "garlic")
        );

        await Assert
            .That(GetNutrientTotal(recipe, Nutrient.Calories).Amount)
            .IsEqualTo(new Rational(894, 100));
    }

    [Test]
    public async Task A_recipe_with_no_counted_line_has_no_nutrition()
    {
        var recipe = CreateRecipe(
            new RecipeYield(4, null, "servings"),
            CreateLine("salt to taste", Quantity.ToTaste(), "salt"),
            CreateLine("1 cup dragon scales", Quantity.Exact(1, Unit.Cup), "dragon scales")
        );

        await Assert.That(recipe.Nutrition).IsNull();
    }
}
