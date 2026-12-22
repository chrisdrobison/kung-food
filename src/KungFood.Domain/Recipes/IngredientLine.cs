using KungFood.Domain.Foods;
using KungFood.Kitchen;

namespace KungFood.Domain.Recipes;

/// <summary>
/// One ingredient. <paramref name="Text"/> is the original text and is always kept; the other parts are optional
/// structure. <paramref name="Quantity"/> is an exact amount or an exact range and carries the unit.
/// </summary>
public sealed record IngredientLine(
    Guid Id,
    string Text,
    Quantity? Quantity,
    string? Food,
    string? Note
)
{
    /// <summary>The catalogue food this line is about. Never stored: read handlers work it out (<see cref="RecipeFoods"/>), so a saved recipe has none.</summary>
    public Food? KnownFood { get; init; }

    /// <summary>The recipe of the household this line uses, or null. Stored.</summary>
    public Guid? SubRecipeId { get; init; }

    /// <summary>The title of <see cref="SubRecipeId"/>'s recipe. Never stored: reads work it out, so a saved recipe has none.</summary>
    public string? SubRecipeTitle { get; init; }

    /// <summary>What the recipe of <see cref="SubRecipeId"/> makes. Never stored: reads work it out, like <see cref="SubRecipeTitle"/>.</summary>
    public RecipeYield? SubRecipeYield { get; init; }

    /// <summary>
    /// The factor that makes the linked recipe produce what the line asks for, or null when the line has no link read, no amount or no
    /// way to compare it with the recipe's yield. Worked out when read, never stored.
    /// </summary>
    public Rational? SubRecipeScale =>
        SubRecipeTitle is null
            ? null
            : Kitchen.SubRecipeScale.CalculateFactor(
                Quantity,
                Food,
                SubRecipeYield?.Amount,
                SubRecipeYield?.Unit
            );

    /// <summary>
    /// What the line's amount weighs by the known food's USDA portions, or null when the food is unknown, a weight is already stated, or
    /// no portion fits. Worked out when read, never stored.
    /// </summary>
    public FoodWeight? EstimatedWeight =>
        KnownFood is { Portions.Count: > 0 } food
        && FoodWeigher.Weigh(
            Quantity,
            Text,
            [.. food.Portions.Select(p => p.ToWeightPortion())],
            food.Unsized
        )
            is { Estimated: true } weight
            ? weight
            : null;

    /// <summary>
    /// The grams the line counts for nutrition: the weight it states, else its estimated weight, at the low end of a range. Null when
    /// the food is unknown, the line links a recipe, or no weight is known. Worked out when read, never stored.
    /// </summary>
    public Rational? NutritionGrams =>
        SubRecipeId is null
        && KnownFood is { Nutrients: not null } food
        && FoodWeigher.Weigh(
            Quantity,
            Text,
            [.. food.Portions.Select(p => p.ToWeightPortion())],
            food.Unsized
        )
            is { } weight
            ? weight.Grams
            : null;
}
