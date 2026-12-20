using KungFood.Kitchen;

namespace KungFood.FoodWeights;

/// <summary>A nutrient, its USDA nutrient id and the name and unit <c>nutrient.csv</c> must give that id.</summary>
public sealed record NutrientSpec(Nutrient Nutrient, int UsdaId, string Name, string Unit)
{
    public static IReadOnlyList<NutrientSpec> All { get; } =
    [
        new(Nutrient.Calories, 1008, "Energy", "KCAL"),
        new(Nutrient.Fat, 1004, "Total lipid (fat)", "G"),
        new(Nutrient.SaturatedFat, 1258, "Fatty acids, total saturated", "G"),
        new(Nutrient.Carbohydrate, 1005, "Carbohydrate, by difference", "G"),
        new(Nutrient.Fiber, 1079, "Fiber, total dietary", "G"),
        new(Nutrient.Sugars, 2000, "Sugars, Total", "G"),
        new(Nutrient.Protein, 1003, "Protein", "G"),
        new(Nutrient.Sodium, 1093, "Sodium, Na", "MG"),
    ];
}
