using KungFood.Kitchen;

namespace KungFood.Domain.Recipes;

/// <summary>
/// What a recipe's counted lines hold ([ADR 0153](../../../doc/decisions/0153-nutrition-per-serving.md)): per serving when the yield has an
/// amount, else for the whole recipe. <paramref name="Counted"/> of <paramref name="Lines"/> lines are in it; the others are
/// <paramref name="NotCounted"/>. Worked out when the recipe is read, never stored.
/// </summary>
public sealed record RecipeNutrition(
    NutritionBasis Basis,
    Rational? Servings,
    int Counted,
    int Lines,
    IReadOnlyList<Guid> NotCounted,
    IReadOnlyList<NutrientTotal> Nutrients
)
{
    /// <summary>The nutrition of the recipe's lines, or null when no line is counted.</summary>
    public static RecipeNutrition? Calculate(Recipe recipe)
    {
        var lines = recipe.IngredientGroups.SelectMany(g => g.Lines).ToList();
        var counted = lines
            .Where(l => l.NutritionGrams is not null)
            .Select(l => new NutritionLine(l.NutritionGrams!.Value, l.KnownFood!.Nutrients!))
            .ToList();
        if (counted.Count == 0)
            return null;

        var servings = recipe.Yield?.Amount is { Sign: > 0 } amount ? amount : (Rational?)null;
        return new RecipeNutrition(
            servings is null ? NutritionBasis.Recipe : NutritionBasis.Serving,
            servings,
            counted.Count,
            lines.Count,
            [.. lines.Where(l => l.NutritionGrams is null).Select(l => l.Id)],
            NutritionCalculator.Total(counted, servings)
        );
    }
}
