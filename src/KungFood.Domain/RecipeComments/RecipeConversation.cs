namespace KungFood.Domain.RecipeComments;

/// <summary>The comments on a recipe in one cookbook, oldest first.</summary>
public sealed record RecipeConversation(
    Guid CookbookId,
    string CookbookName,
    IReadOnlyList<RecipeCommentView> Comments
);
