namespace KungFood.Domain.RecipeComments;

/// <summary>
/// What someone wrote about a recipe in one cookbook. It is kept by the household that has the cookbook.
/// <paramref name="WrittenBy"/> and <paramref name="WrittenByHouseholdId"/> are ids only; the names are read when the comment is shown.
/// </summary>
public sealed record RecipeComment(
    Guid Id,
    Guid CookbookId,
    Guid RecipeId,
    string Text,
    Guid WrittenBy,
    Guid WrittenByHouseholdId,
    DateTimeOffset WrittenAt
);
