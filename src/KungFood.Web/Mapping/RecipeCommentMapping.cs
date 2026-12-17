using KungFood.Contracts;

namespace KungFood.Web.Mapping;

internal static class RecipeCommentMapping
{
    public static RecipeCommentItem ToItem(this Domain.RecipeComments.RecipeCommentView view) =>
        new(
            view.Comment.Id,
            view.Comment.Text,
            view.Comment.WrittenAt,
            view.CanDelete,
            view.WriterName,
            view.HouseholdName
        );

    public static RecipeConversation ToItem(this Domain.RecipeComments.RecipeConversation part) =>
        new(part.CookbookId, part.CookbookName, [.. part.Comments.Select(c => c.ToItem())]);
}
