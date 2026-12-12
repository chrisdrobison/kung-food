namespace KungFood.Web.Mcp.Outputs;

/// <param name="Id">The saved recipe's id.</param>
/// <param name="Version">The recipe's version now; give it as <c>version</c> to change the recipe again.</param>
/// <param name="Action">made or changed.</param>
/// <param name="Recipe">The recipe as saved, in the shape get_recipe gives: as written (scale 1), in US units.</param>
/// <param name="UnsureLines">The ingredient lines the parser could not read, saved as their text only; empty when every line was read.</param>
/// <param name="Resembles">For a recipe just made, the household's existing recipe it looks like; the new recipe was saved anyway. Null when none.</param>
/// <param name="Next">What to tell the person; null when there is nothing to check.</param>
internal sealed record SavedRecipeOutput(
    Guid Id,
    int Version,
    string Action,
    RecipeOutput Recipe,
    IReadOnlyList<UnsureLineOutput> UnsureLines,
    SimilarRecipeOutput? Resembles,
    string? Next
);
