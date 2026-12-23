using KungFood.Domain.Households;
using KungFood.Domain.Recipes;

namespace KungFood.Application.Recipes;

/// <summary>Reads the current version of a recipe of the caller's household with its amounts worked out, for a print page.</summary>
/// <param name="Scale">An exact amount as text ("3/2"); null is the recipe as written.</param>
public sealed record GetPrintableRecipe(
    Caller Caller,
    Guid RecipeId,
    string? Scale = null,
    RecipeAmountView View = RecipeAmountView.Us
) : IHouseholdScoped;
