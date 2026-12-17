namespace KungFood.Domain.Recipes;

/// <summary>
/// Whose recipe a copy was made from: the household's name as it was then, the cookbook and recipe it was read in, that recipe's version, and when the copy was made.
/// Set once; no version holds it, and nothing ties it to the other household, so it stays when the original is gone.
/// </summary>
public sealed record CopiedFrom(
    string HouseholdName,
    Guid CookbookId,
    Guid RecipeId,
    int Version,
    DateTimeOffset CopiedAt
);
