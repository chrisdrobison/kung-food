using KungFood.Domain.Foods;

namespace KungFood.Domain.Eaters;

public static class EaterFoodRules
{
    public const int MaxPerEater = 50;

    /// <summary>The first thing wrong with a list to keep for an eater, or null: too long, a food twice, or a food the catalogue lacks.</summary>
    public static EaterFoodsFault? FindFault(
        IReadOnlyList<EaterFoodExclusion> foods,
        FoodCatalogue catalogue
    )
    {
        if (foods.Count > MaxPerEater)
            return new EaterFoodsFault(EaterFoodsProblem.TooMany, null);

        var repeated = foods.GroupBy(f => f.FoodId).FirstOrDefault(g => g.Count() > 1);
        if (repeated is not null)
            return new EaterFoodsFault(EaterFoodsProblem.FoodRepeated, repeated.Key);

        return foods.FirstOrDefault(f => catalogue.Find(f.FoodId) is null) is { } unknown
            ? new EaterFoodsFault(EaterFoodsProblem.UnknownFood, unknown.FoodId)
            : null;
    }

    /// <summary>The list with each food named by the catalogue, allergies first, then by food name, ignoring case.</summary>
    public static IReadOnlyList<EaterFoodExclusion> NameFoods(
        IEnumerable<EaterFoodExclusion> foods,
        FoodCatalogue catalogue
    ) =>
        [
            .. foods
                .Select(f =>
                    catalogue.Find(f.FoodId) is { } food ? f with { FoodName = food.Name } : f
                )
                .OrderBy(f => f.Kind)
                .ThenBy(f => f.FoodName, StringComparer.InvariantCultureIgnoreCase)
                .ThenBy(f => f.FoodId, StringComparer.Ordinal),
        ];

    public static Eater NameFoods(this Eater eater, FoodCatalogue catalogue) =>
        eater with
        {
            FoodExclusions = NameFoods(eater.FoodExclusions, catalogue),
        };
}
