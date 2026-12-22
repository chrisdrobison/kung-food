using KungFood.Domain.Foods;
using KungFood.Kitchen;

namespace KungFood.DataSources.Postgres.Foods;

/// <summary>A food of the shared catalogue. Reference data: no household.</summary>
public sealed class Food
{
    public string Id { get; set; } = "";

    public string Name { get; set; } = "";

    public FoodCategory Category { get; set; }

    public FoodAisle Aisle { get; set; }

    public int? FdcId { get; set; }
    public string? Unsized { get; set; }

    public ScaleMode ScaleMode { get; set; }

    /// <summary>What 100 g of the food holds; null when unknown, never zero.</summary>
    public decimal? Calories { get; set; }

    public decimal? Fat { get; set; }

    public decimal? SaturatedFat { get; set; }

    public decimal? Carbohydrate { get; set; }

    public decimal? Fiber { get; set; }

    public decimal? Sugars { get; set; }

    public decimal? Protein { get; set; }

    public decimal? Sodium { get; set; }

    public List<FoodName> Names { get; set; } = [];

    public List<FoodPortion> Portions { get; set; } = [];

    public void SetNutrients(FoodNutrients? nutrients)
    {
        Calories = ToColumnValue(nutrients?.Calories);
        Fat = ToColumnValue(nutrients?.Fat);
        SaturatedFat = ToColumnValue(nutrients?.SaturatedFat);
        Carbohydrate = ToColumnValue(nutrients?.Carbohydrate);
        Fiber = ToColumnValue(nutrients?.Fiber);
        Sugars = ToColumnValue(nutrients?.Sugars);
        Protein = ToColumnValue(nutrients?.Protein);
        Sodium = ToColumnValue(nutrients?.Sodium);
    }

    public FoodNutrients? ToNutrients() =>
        new FoodNutrients(
            ToRational(Calories),
            ToRational(Fat),
            ToRational(SaturatedFat),
            ToRational(Carbohydrate),
            ToRational(Fiber),
            ToRational(Sugars),
            ToRational(Protein),
            ToRational(Sodium)
        )
            is { } nutrients
        && nutrients.ListKnownValues().Any()
            ? nutrients
            : null;

    private static decimal? ToColumnValue(Rational? value) =>
        value is { } amount ? ExactDecimal.ToDecimal(amount) : null;

    private static Rational? ToRational(decimal? value) =>
        value is { } amount ? ExactDecimal.FromDecimal(amount) : null;
}
