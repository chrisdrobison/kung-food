namespace KungFood.Domain.Recipes;

/// <summary>A recipe: a title, ordered ingredient groups and ordered step groups.</summary>
public sealed record Recipe(
    Guid Id,
    string Title,
    IReadOnlyList<IngredientGroup> IngredientGroups,
    IReadOnlyList<StepGroup> StepGroups,
    DateTimeOffset CreatedAt
);
