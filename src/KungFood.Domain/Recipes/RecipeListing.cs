using KungFood.Domain.CookLog;
using KungFood.Domain.RecipePhotos;

namespace KungFood.Domain.Recipes;

/// <summary>What a list of recipes shows of each one.</summary>
/// <param name="Yield">What the recipe makes; only the list of a household's recipes fills it.</param>
/// <param name="Match">Where a search matched, when not in the title.</param>
/// <param name="LastCookedOn">The newest date in the recipe's cook log.</param>
/// <param name="TotalMinutes">The stored total time; <see cref="ShownMinutes"/> is what a list shows.</param>
/// <param name="Verdicts">Each eater's newest verdict, in the household's order; null when there is none.</param>
/// <param name="CookbookIds">The household's cookbooks that hold the recipe; null when there is none.</param>
public sealed record RecipeListing(
    Guid Id,
    string Title,
    DateTimeOffset CreatedAt,
    RecipePhoto? Photo = null,
    RecipeMatch? Match = null,
    IReadOnlyList<string>? Tags = null,
    DateOnly? LastCookedOn = null,
    int? TotalMinutes = null,
    int? PrepMinutes = null,
    int? CookMinutes = null,
    IReadOnlyList<ListedVerdict>? Verdicts = null,
    IReadOnlyList<Guid>? CookbookIds = null,
    RecipeYield? Yield = null
)
{
    /// <summary>The total time, or when there is none but both parts are given, their sum. The sum is never stored.</summary>
    public int? ShownMinutes => TotalMinutes ?? (PrepMinutes + CookMinutes);
}
