using KungFood.Domain.CookLog;
using KungFood.Domain.RecipePhotos;

namespace KungFood.Domain.Recipes;

/// <summary>
/// A recipe: a title, ordered ingredient groups and ordered step groups. <paramref name="Version"/> starts at 1 and
/// goes up by one on every update. <paramref name="Provenance"/> is set when the recipe was saved from an import and never changes after.
/// <paramref name="Photo"/> is kept beside the recipe and is not part of any version: handlers fill it in when they read, and saving or restoring a version never touches it.
/// <see cref="Yield"/>, the three times (whole minutes), <see cref="Notes"/> and <see cref="Tags"/> are content: kept in every version, shown in its history and restored with it.
/// </summary>
public sealed record Recipe(
    Guid Id,
    string Title,
    IReadOnlyList<IngredientGroup> IngredientGroups,
    IReadOnlyList<StepGroup> StepGroups,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt,
    int Version,
    RecipeProvenance? Provenance = null,
    RecipePhoto? Photo = null
)
{
    public RecipeYield? Yield { get; init; }

    public int? PrepMinutes { get; init; }

    public int? CookMinutes { get; init; }

    public int? TotalMinutes { get; init; }

    public IReadOnlyList<string> Notes { get; init; } = [];

    /// <summary>Set once, when the recipe is a copy of another household's. Like <see cref="Provenance"/> it never changes after and is in no version.</summary>
    public CopiedFrom? CopiedFrom { get; init; }

    /// <summary>Labels as the member typed them, in order. No two share a <see cref="TagKey"/>.</summary>
    public IReadOnlyList<string> Tags { get; init; } = [];

    /// <summary>Read from the recipe's cook log when a handler reads the recipe. Like the photo it is not part of any version.</summary>
    public CookLogSummary? CookLog { get; init; }

    /// <summary>Foods on its lines that an eater does not eat, worked out when a handler reads the recipe. Null when it was not worked out; never stored.</summary>
    public IReadOnlyList<Eaters.RecipeFoodConflict>? FoodConflicts { get; init; }

    /// <summary>What the recipe's lines hold, from the foods on them. Null when no line is counted.</summary>
    public RecipeNutrition? Nutrition => RecipeNutrition.Of(this);
}
