namespace KungFood.Kitchen.Tests;

public class HouseholdPortionsTests
{
    private static WeightPortion Usda(string measure, string? preparation, long grams) =>
        new(measure, preparation, Rational.One, grams);

    private static WeightPortion Household(string measure, string? preparation, long grams) =>
        new(measure, preparation, Rational.One, grams, WeightSource.Household);

    [Test]
    public async Task A_volume_weight_replaces_every_USDA_volume_portion_with_the_same_preparation()
    {
        var usda = new[]
        {
            Usda("cup", null, 125),
            Usda("tbsp", null, 8),
            Usda("cup", "sifted", 105),
            Usda("stick", null, 113),
        };

        var merged = HouseholdPortions.Merge(usda, [Household("tsp", null, 3)]);

        await Assert
            .That(merged)
            .IsEquivalentTo([
                Usda("cup", "sifted", 105),
                Usda("stick", null, 113),
                Household("tsp", null, 3),
            ]);
    }

    [Test]
    public async Task A_count_weight_replaces_only_the_USDA_portion_of_its_measure_and_preparation()
    {
        var usda = new[]
        {
            Usda("large", null, 50),
            Usda("medium", null, 44),
            Usda("large", "whole", 60),
        };

        var merged = HouseholdPortions.Merge(usda, [Household("large", null, 56)]);

        await Assert
            .That(merged)
            .IsEquivalentTo([
                Usda("medium", null, 44),
                Usda("large", "whole", 60),
                Household("large", null, 56),
            ]);
    }

    [Test]
    public async Task A_weight_USDA_has_nothing_like_is_added_and_no_weights_leave_the_portions_as_they_are()
    {
        var usda = new[] { Usda("cup", null, 125) };

        await Assert
            .That(HouseholdPortions.Merge(usda, [Household("small", null, 90)]))
            .IsEquivalentTo([Usda("cup", null, 125), Household("small", null, 90)]);
        await Assert.That(HouseholdPortions.Merge(usda, [])).IsEquivalentTo(usda);
    }
}
