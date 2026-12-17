namespace KungFood.Contracts;

/// <summary>Whose recipe a copy was made from. Set when the copy is saved; later edits never change it, and nothing ties it to the other household, so it stays when the original is gone.</summary>
/// <param name="HouseholdName">The name of the household that had the recipe, as it was when the copy was made.</param>
/// <param name="CookbookId">The cookbook the recipe was read in.</param>
/// <param name="RecipeId">The original recipe's id. With the cookbook it names the shared recipe's page, which may no longer exist.</param>
/// <param name="CopiedAt">When the copy was made.</param>
public sealed record RecipeCopyOriginDetail(
    string HouseholdName,
    Guid CookbookId,
    Guid RecipeId,
    DateTimeOffset CopiedAt
);
