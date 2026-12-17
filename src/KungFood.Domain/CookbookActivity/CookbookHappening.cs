namespace KungFood.Domain.CookbookActivity;

/// <summary>One thing that happened to a recipe in a cookbook, read from what is kept: who did it, from which household, and when.</summary>
/// <param name="RecipeTitle">The recipe's title now.</param>
/// <param name="Comment">The comment's text, for a comment.</param>
public sealed record CookbookHappening(
    CookbookActivityKind Kind,
    Guid RecipeId,
    string RecipeTitle,
    Guid AccountId,
    Guid HouseholdId,
    DateTimeOffset At,
    string? Comment
);
