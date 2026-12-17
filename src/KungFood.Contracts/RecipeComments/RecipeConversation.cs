namespace KungFood.Contracts;

/// <summary>What was said about a recipe in one cookbook of the household.</summary>
/// <param name="CookbookId">The cookbook's id.</param>
/// <param name="CookbookName">Its name.</param>
/// <param name="Comments">The comments, oldest first. Empty when the cookbook is shared and nobody has commented.</param>
public sealed record RecipeConversation(
    Guid CookbookId,
    string CookbookName,
    IReadOnlyList<RecipeCommentItem> Comments
);
