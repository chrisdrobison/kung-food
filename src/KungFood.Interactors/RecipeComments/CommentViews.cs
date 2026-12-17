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
        var writers = new Dictionary<Guid, string?>();
        var houses = new Dictionary<Guid, string?>();
        var views = new List<RecipeCommentView>();
        foreach (var comment in comments)
        {
            if (!writers.TryGetValue(comment.WrittenBy, out var writer))
                writers[comment.WrittenBy] = writer = (
                    await accounts.FindAsync(comment.WrittenBy, cancellationToken)
                )?.DisplayName;
            if (!houses.TryGetValue(comment.WrittenByHouseholdId, out var house))
                houses[comment.WrittenByHouseholdId] = house = (
                    await households.FindAsync(comment.WrittenByHouseholdId, cancellationToken)
                )?.Name;
            views.Add(
                new RecipeCommentView(
                    comment,
                    writer,
                    house,
                    RecipeCommentRules.MayDelete(comment, callerAccountId, callerHasCookbook)
                )
            );
        }

        return views;
    }
}
