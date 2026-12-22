namespace KungFood.Kitchen;

/// <summary>How a nutrient is rounded for display, as a label does ([ADR 0153](../../doc/decisions/0153-nutrition-per-serving.md)).</summary>
public static class NutritionLabel
{
    private static readonly Rational Half = new(1, 2);

    /// <summary>The amount as the label shows it: <c>240</c>, <c>2.5</c>. Halves round up.</summary>
    public static string FormatAmount(Nutrient nutrient, Rational amount)
    {
        if (Step(nutrient, amount) is not { } step)
            return "0";
        var rounded = RationalRounding.Nearest(amount, step);
        var whole = RationalRounding.Floor(rounded);
        return rounded == new Rational(whole) ? whole.ToString() : $"{whole}.5";
    }

    /// <summary>The step the amount rounds to, or null when it is small enough to show as 0.</summary>
    private static Rational? Step(Nutrient nutrient, Rational amount) =>
        nutrient switch
        {
            Nutrient.Calories => Banded(amount, 5, 50, 5, 10),
            Nutrient.Sodium => Banded(amount, 5, 140, 5, 10),
            Nutrient.Fat or Nutrient.SaturatedFat => amount < Half ? null
            : amount < 5 ? Half
            : Rational.One,
            _ => amount < Half ? null : Rational.One,
        };

    private static Rational? Banded(Rational amount, long floor, long top, long low, long high) =>
        amount < floor ? null
        : amount <= top ? low
        : high;
}
