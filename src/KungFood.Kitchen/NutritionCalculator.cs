namespace KungFood.Kitchen;

/// <summary>Adds up what the counted lines of a recipe hold, exactly ([ADR 0153](../../doc/decisions/0153-nutrition-per-serving.md)).</summary>
public static class NutritionCalculator
{
    /// <summary>
    /// Each nutrient some line has a value for, in label order: the sum of <c>grams × amount / 100</c>, divided by
    /// <paramref name="servings"/> when given. A nutrient no line has a value for is left out.
    /// </summary>
    public static IReadOnlyList<NutrientTotal> Total(
        IReadOnlyList<NutritionLine> lines,
        Rational? servings
    )
    {
        if (servings is { Sign: <= 0 })
            throw new ArgumentOutOfRangeException(nameof(servings));

        var divisor = (servings ?? Rational.One) * 100;
        var totals = new List<NutrientTotal>();
        foreach (var nutrient in Enum.GetValues<Nutrient>())
        {
            var known = lines
                .Select(line => (line.Grams, Per100: line.Per100Grams.FindAmount(nutrient)))
                .Where(l => l.Per100 is not null)
                .ToList();
            if (known.Count == 0)
                continue;
            var sum = known.Aggregate(Rational.Zero, (s, l) => s + l.Grams * l.Per100!.Value);
            totals.Add(new NutrientTotal(nutrient, sum / divisor, known.Count < lines.Count));
        }
        return totals;
    }
}
