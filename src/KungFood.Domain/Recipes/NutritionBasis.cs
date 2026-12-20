namespace KungFood.Domain.Recipes;

/// <summary>What a recipe's nutrition is for: one serving, or the whole recipe when its yield has no amount.</summary>
public enum NutritionBasis
{
    Serving,
    Recipe,
}
