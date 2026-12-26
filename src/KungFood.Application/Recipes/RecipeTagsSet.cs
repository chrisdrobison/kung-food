namespace KungFood.Application.Recipes;

/// <param name="Version">The recipe's version now.</param>
/// <param name="Tags">The recipe's tags now, in order.</param>
/// <param name="Before">The tags it had before, in order; the same as <paramref name="Tags"/> when nothing changed.</param>
public sealed record RecipeTagsSet(
    Guid RecipeId,
    string Title,
    int Version,
    IReadOnlyList<string> Tags,
    IReadOnlyList<string> Before
);
