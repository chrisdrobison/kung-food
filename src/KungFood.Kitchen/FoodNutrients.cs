namespace KungFood.Kitchen;

/// <summary>What 100 g of a food holds. A nutrient with no value is unknown, never zero.</summary>
public sealed record FoodNutrients(
    Rational? Calories = null,
    Rational? Fat = null,
    Rational? SaturatedFat = null,
    Rational? Carbohydrate = null,
    Rational? Fiber = null,
    Rational? Sugars = null,
    Rational? Protein = null,
    Rational? Sodium = null
)
{
    public Rational? FindAmount(Nutrient nutrient) =>
        nutrient switch
        {
            Nutrient.Calories => Calories,
            Nutrient.Fat => Fat,
            Nutrient.SaturatedFat => SaturatedFat,
            Nutrient.Carbohydrate => Carbohydrate,
            Nutrient.Fiber => Fiber,
            Nutrient.Sugars => Sugars,
            Nutrient.Protein => Protein,
            Nutrient.Sodium => Sodium,
            _ => throw new ArgumentOutOfRangeException(nameof(nutrient)),
        };

    /// <summary>The nutrients that have a value, in label order.</summary>
    public IEnumerable<(Nutrient Nutrient, Rational Per100Grams)> ListKnownValues() =>
        Enum.GetValues<Nutrient>()
            .Select(n => (Nutrient: n, Value: FindAmount(n)))
            .Where(n => n.Value is not null)
            .Select(n => (n.Nutrient, n.Value!.Value));

    public static FoodNutrients From(IEnumerable<(Nutrient Nutrient, Rational Per100Grams)> values)
    {
        var map = values.ToDictionary(v => v.Nutrient, v => (Rational?)v.Per100Grams);
        return new FoodNutrients(
            map.GetValueOrDefault(Nutrient.Calories),
            map.GetValueOrDefault(Nutrient.Fat),
            map.GetValueOrDefault(Nutrient.SaturatedFat),
            map.GetValueOrDefault(Nutrient.Carbohydrate),
            map.GetValueOrDefault(Nutrient.Fiber),
            map.GetValueOrDefault(Nutrient.Sugars),
            map.GetValueOrDefault(Nutrient.Protein),
            map.GetValueOrDefault(Nutrient.Sodium)
        );
    }
}
