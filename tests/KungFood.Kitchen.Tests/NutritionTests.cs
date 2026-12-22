namespace KungFood.Kitchen.Tests;

public class NutritionTests
{
    public static IEnumerable<LabelRoundingRow> Rounding() => NutritionFixtures.Rounding;

    public static IEnumerable<NutritionTotalsRow> Totals() => NutritionFixtures.Totals;

    [Test]
    [MethodDataSource(nameof(Rounding))]
    public async Task Every_label_row_rounds_as_the_golden_table_says(LabelRoundingRow row)
    {
        await Assert
            .That(NutritionLabel.FormatAmount(row.Nutrient, row.Amount))
            .IsEqualTo(row.Shown)
            .Because($"row '{row.Id}'");
    }

    [Test]
    [MethodDataSource(nameof(Totals))]
    public async Task Every_totals_row_adds_up_as_the_golden_table_says(NutritionTotalsRow row)
    {
        var total = NutritionCalculator.Total(row.Lines, row.Servings);

        await Assert.That(total).IsEquivalentTo(row.Expected).Because($"row '{row.Id}'");
        await Assert
            .That(string.Join(' ', total.Select(t => t.Nutrient)))
            .IsEqualTo(string.Join(' ', row.Expected.Select(t => t.Nutrient)))
            .Because($"row '{row.Id}' order");
    }

    [Test]
    public async Task The_label_table_has_both_edges_of_every_band()
    {
        foreach (var nutrient in Enum.GetValues<Nutrient>())
            await Assert
                .That(Rounding().Count(r => r.Nutrient == nutrient))
                .IsGreaterThanOrEqualTo(2)
                .Because($"rows for {nutrient}");
        await Assert.That(Rounding().Count()).IsGreaterThanOrEqualTo(50);
    }
}
