namespace KungFood.Domain.Recipes;

/// <summary>
/// A recipe: a title, ordered ingredient groups and ordered step groups. <paramref name="Version"/> starts at 1 and
/// goes up by one on every update. <paramref name="Provenance"/> is set when the recipe was saved from an import and never changes after.
/// </summary>
public sealed record Recipe(
    Guid Id,
    string Title,
    IReadOnlyList<IngredientGroup> IngredientGroups,
    IReadOnlyList<StepGroup> StepGroups,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt,
    int Version,
    RecipeProvenance? Provenance = null
);
