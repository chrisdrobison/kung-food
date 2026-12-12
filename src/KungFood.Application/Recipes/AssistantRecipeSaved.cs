using KungFood.Domain.Imports;
using KungFood.Domain.Recipes;

namespace KungFood.Application.Recipes;

/// <param name="Recipe">The recipe as saved, as written (scale 1) in US units.</param>
/// <param name="Made">True when a recipe was made; false when one was changed.</param>
/// <param name="UnsureLines">The ingredient lines the parser could not read, in order.</param>
/// <param name="Resembles">For a recipe just made, the household's existing recipe it looks most like; null when none or when a recipe was changed.</param>
public sealed record AssistantRecipeSaved(
    ScaledRecipe Recipe,
    bool Made,
    IReadOnlyList<UnsureLine> UnsureLines,
    ImportDuplicate? Resembles
);
