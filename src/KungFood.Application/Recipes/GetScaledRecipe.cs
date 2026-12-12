using KungFood.Domain.Households;
using KungFood.Domain.Recipes;

namespace KungFood.Application.Recipes;

/// <summary>
/// Reads one recipe in the caller's household with its ingredient lines worked out at a scale and shown in <paramref name="Units"/>.
/// <paramref name="Scale"/> is an exact amount as text ("3/2", "2", "1.5"); <paramref name="Servings"/> is the wanted yield as text and needs a recipe
/// whose yield has an amount. Give at most one; neither means the recipe as written.
/// </summary>
public sealed record GetScaledRecipe(
    Caller Caller,
    Guid RecipeId,
    string? Scale = null,
    string? Servings = null,
    RecipeUnits Units = RecipeUnits.Us
) : IHouseholdScoped;
