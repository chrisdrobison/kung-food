using KungFood.Domain.RecipePhotos;

namespace KungFood.Domain.Recipes;

/// <summary>
/// What a list of recipes shows of each one: <paramref name="Photo"/> is the recipe's photo when it has one.
/// <paramref name="Match"/> is set only on a search result whose match is not in the title. <paramref name="Tags"/> are the recipe's tags as typed.
/// <paramref name="LastCookedOn"/> is the newest date in the recipe's cook log, when it has one.
/// <paramref name="TotalMinutes"/> is the recipe's total time, set only by the plain list.
/// </summary>
public sealed record RecipeListing(
    Guid Id,
    string Title,
    DateTimeOffset CreatedAt,
    RecipePhoto? Photo = null,
    RecipeMatch? Match = null,
    IReadOnlyList<string>? Tags = null,
    DateOnly? LastCookedOn = null,
    int? TotalMinutes = null
);
