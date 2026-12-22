namespace KungFood.Kitchen.Tests;

public class HouseholdPortionsTests
{
    private static WeightPortion CreateUsdaPortion(
        string measure,
        string? preparation,
        long grams
    ) => new(measure, preparation, Rational.One, grams);

    private static WeightPortion CreateHouseholdPortion(
        string measure,
        string? preparation,
        long grams
    ) => new(measure, preparation, Rational.One, grams, WeightSource.Household);

    [Test]
    public async Task A_volume_weight_replaces_every_USDA_volume_portion_with_the_same_preparation()
    {
        var usda = new[]
        {
            CreateUsdaPortion("cup", null, 125),
            CreateUsdaPortion("tbsp", null, 8),
            CreateUsdaPortion("cup", "sifted", 105),
            CreateUsdaPortion("stick", null, 113),
        };

        var merged = HouseholdPortions.Merge(usda, [CreateHouseholdPortion("tsp", null, 3)]);

        await Assert
            .That(merged)
            .IsEquivalentTo([
                CreateUsdaPortion("cup", "sifted", 105),
                CreateUsdaPortion("stick", null, 113),
                CreateHouseholdPortion("tsp", null, 3),
            ]);
    }

    [Test]
    public async Task A_count_weight_replaces_only_the_USDA_portion_of_its_measure_and_preparation()
    {
        var usda = new[]
        {
            CreateUsdaPortion("large", null, 50),
            CreateUsdaPortion("medium", null, 44),
            CreateUsdaPortion("large", "whole", 60),
        };

        var merged = HouseholdPortions.Merge(usda, [CreateHouseholdPortion("large", null, 56)]);

        await Assert
            .That(merged)
            .IsEquivalentTo([
                CreateUsdaPortion("medium", null, 44),
                CreateUsdaPortion("large", "whole", 60),
                CreateHouseholdPortion("large", null, 56),
            ]);
    }

    [Test]
    public async Task A_weight_USDA_has_nothing_like_is_added_and_no_weights_leave_the_portions_as_they_are()
    {
        var usda = new[] { CreateUsdaPortion("cup", null, 125) };

        await Assert
            .That(HouseholdPortions.Merge(usda, [CreateHouseholdPortion("small", null, 90)]))
            .IsEquivalentTo([
                CreateUsdaPortion("cup", null, 125),
                CreateHouseholdPortion("small", null, 90),
            ]);
        await Assert.That(HouseholdPortions.Merge(usda, [])).IsEquivalentTo(usda);
    }
}
