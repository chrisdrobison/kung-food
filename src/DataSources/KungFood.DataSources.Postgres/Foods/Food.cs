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
        Calories = Column(nutrients?.Calories);
        Fat = Column(nutrients?.Fat);
        SaturatedFat = Column(nutrients?.SaturatedFat);
        Carbohydrate = Column(nutrients?.Carbohydrate);
        Fiber = Column(nutrients?.Fiber);
        Sugars = Column(nutrients?.Sugars);
        Protein = Column(nutrients?.Protein);
        Sodium = Column(nutrients?.Sodium);
    }

    public FoodNutrients? ToNutrients() =>
        new FoodNutrients(
            Row(Calories),
            Row(Fat),
            Row(SaturatedFat),
            Row(Carbohydrate),
            Row(Fiber),
            Row(Sugars),
            Row(Protein),
            Row(Sodium)
        )
            is { } nutrients
        && nutrients.Known().Any()
            ? nutrients
            : null;

    private static decimal? Column(Rational? value) =>
        value is { } amount ? ExactDecimal.ToDecimal(amount) : null;

    private static Rational? Row(decimal? value) =>
        value is { } amount ? ExactDecimal.FromDecimal(amount) : null;
}
