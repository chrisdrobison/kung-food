using KungFood.Domain.Foods;
using KungFood.Domain.Recipes;
using KungFood.Kitchen;

namespace KungFood.Specs.Rules.Foods;

public class HouseholdFoodWeightRules
{
    [Test]
    [Arguments("cup", "23.7")]
    [Arguments("cup", "473.1")]
    [Arguments("tbsp", "1.5")]
    [Arguments("tsp", "0.5")]
    [Arguments("floz", "3")]
    [Arguments("large", "56")]
    [Arguments("clove", "0.1")]
    [Arguments("each", "5000")]
    public async Task A_plausible_weight_is_accepted(string measure, string grams)
    {
        await Assert
            .That(HouseholdFoodWeights.Check(measure, null, ExactDecimal.Parse(grams)))
            .IsNull();
    }

    [Test]
    [Arguments("cup", "23.6")]
    [Arguments("cup", "473.2")]
    [Arguments("cup", "1250")]
    [Arguments("tbsp", "0.8")]
    [Arguments("tsp", "10")]
    [Arguments("large", "0")]
    [Arguments("large", "5000.1")]
    public async Task A_volume_weight_outside_a_tenth_to_two_grams_a_millilitre_and_a_count_weight_outside_zero_to_5000_are_out_of_range(
        string measure,
        string grams
    )
    {
        await Assert
            .That(HouseholdFoodWeights.Check(measure, null, ExactDecimal.Parse(grams)))
            .IsEqualTo(HouseholdWeightProblem.OutOfRange);
    }

    [Test]
    public async Task A_measure_or_preparation_the_engine_does_not_know_is_refused()
    {
        await Assert
            .That(HouseholdFoodWeights.Check("pinch", null, 5))
            .IsEqualTo(HouseholdWeightProblem.MeasureUnknown);
        await Assert
            .That(HouseholdFoodWeights.Check("cup", "fluffy", 120))
            .IsEqualTo(HouseholdWeightProblem.PreparationUnknown);
        await Assert.That(HouseholdFoodWeights.Check("cup", "sifted", 120)).IsNull();
    }

    [Test]
    [Arguments("120", 120, 1)]
    [Arguments("7.5", 15, 2)]
    [Arguments("0.1", 1, 10)]
    public async Task Grams_are_read_exactly_from_a_decimal_of_at_most_one_place(
        string text,
        int numerator,
        int denominator
    )
    {
        await Assert
            .That(HouseholdFoodWeights.ParseGrams(text))
            .IsEqualTo(new Rational(numerator, denominator));
    }

    [Test]
    [Arguments("")]
    [Arguments("abc")]
    [Arguments("1.25")]
    [Arguments("-5")]
    [Arguments("1e3")]
    [Arguments("1,5")]
    [Arguments(null)]
    public async Task Anything_else_is_not_grams(string? text)
    {
        await Assert.That(HouseholdFoodWeights.ParseGrams(text)).IsNull();
    }

    [Test]
    public async Task A_line_of_a_food_with_a_household_weight_is_weighed_from_it_and_says_so()
    {
        var flour = FoodSeed.BuildCatalogue().Match("all-purpose flour", null)!;
        var line = new IngredientLine(
            Guid.NewGuid(),
            "2 cups all-purpose flour",
            Quantity.Exact(2, Unit.Cup),
            null,
            null
        )
        {
            KnownFood = flour.WithHouseholdWeights([
                new HouseholdFoodWeight("flour", "cup", null, 120),
            ]),
        };

        var weight = line.EstimatedWeight!;

        await Assert.That(weight.Grams).IsEqualTo(new Rational(240));
        await Assert.That(weight.Source).IsEqualTo(WeightSource.Household);
        await Assert.That(weight.Basis).IsEqualTo(new WeightBasis("cup", null, 120));
    }

    [Test]
    public async Task Another_foods_weight_changes_nothing_and_USDAs_portions_say_USDA()
    {
        var flour = FoodSeed.BuildCatalogue().Match("all-purpose flour", null)!;
        var line = new IngredientLine(
            Guid.NewGuid(),
            "2 cups all-purpose flour",
            Quantity.Exact(2, Unit.Cup),
            null,
            null
        )
        {
            KnownFood = flour.WithHouseholdWeights([
                new HouseholdFoodWeight("butter", "cup", null, 230),
            ]),
        };

        var weight = line.EstimatedWeight!;

        await Assert.That(weight.Source).IsEqualTo(WeightSource.Usda);
        await Assert.That(weight.Basis!.Measure).IsEqualTo("cup");
        await Assert.That(weight.Grams).IsEqualTo(weight.Basis.Grams * 2);
    }
}
