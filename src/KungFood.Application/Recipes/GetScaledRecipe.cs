using KungFood.Domain.Households;
using KungFood.Domain.Recipes;

namespace KungFood.Application.Recipes;

/// <summary>Reads a recipe with its ingredient lines worked out at a scale or for a yield; as written when neither is given.</summary>
/// <param name="Scale">An exact amount as text ("3/2", "2", "1.5"); not together with a yield.</param>
/// <param name="Servings">The wanted yield as text, for a recipe whose yield has an amount.</param>
public sealed record GetScaledRecipe(
    Caller Caller,
    Guid RecipeId,
    string? Scale = null,
    string? Servings = null,
    RecipeUnits Units = RecipeUnits.Us
) : IHouseholdScoped;
