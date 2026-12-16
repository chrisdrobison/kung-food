using KungFood.Domain.RecipePhotos;

namespace KungFood.Domain.Recipes;

/// <summary>
/// What a list of recipes shows of each one: <paramref name="Photo"/> is the recipe's photo when it has one.
/// <paramref name="Match"/> is set only on a search result whose match is not in the title. <paramref name="Tags"/> are the recipe's tags as typed.
/// <paramref name="LastCookedOn"/> is the newest date in the recipe's cook log, when it has one.
/// <paramref name="TotalMinutes"/> is the stored total time, which planning reads; <paramref name="PrepMinutes"/> and
/// <paramref name="CookMinutes"/> are the stored parts. <see cref="ShownMinutes"/> is what a list shows.
/// </summary>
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
    int? CookMinutes = null
)
{
    /// <summary>The total time, or when there is none but both parts are given, their sum. The sum is never stored.</summary>
    public int? ShownMinutes => TotalMinutes ?? (PrepMinutes + CookMinutes);
}
