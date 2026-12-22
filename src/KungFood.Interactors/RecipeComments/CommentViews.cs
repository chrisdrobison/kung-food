using KungFood.Domain.RecipeComments;
using KungFood.Repositories;

namespace KungFood.Interactors.RecipeComments;

internal static class CommentViews
{
    /// <summary>The comments as the caller reads them, in the order given, with each writer's and household's name read now.</summary>
    public static async Task<IReadOnlyList<RecipeCommentView>> ReadAsync(
        IReadOnlyList<RecipeComment> comments,
        Guid callerAccountId,
        bool callerHasCookbook,
        IAccountRepository accounts,
        IHouseholdRepository households,
        CancellationToken cancellationToken
    )
    {
        var names = new DisplayNameLookup(accounts, households, cancellationToken);
        var views = new List<RecipeCommentView>();
        foreach (var comment in comments)
            views.Add(
                new RecipeCommentView(
                    comment,
                    await names.ReadPersonNameAsync(comment.WrittenBy),
                    await names.ReadHouseholdNameAsync(comment.WrittenByHouseholdId),
                    RecipeCommentRules.MayDelete(comment, callerAccountId, callerHasCookbook)
                )
            );

        return views;
    }
}
