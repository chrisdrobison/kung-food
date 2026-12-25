using KungFood.Repositories;
using Microsoft.EntityFrameworkCore;

namespace KungFood.DataSources.Postgres.RecipeComments;

internal sealed class RecipeCommentRepository(KungFoodDbContext db) : IRecipeCommentRepository
{
    public Task<IReadOnlyList<Domain.RecipeComments.RecipeComment>> ListAsync(
        Guid householdId,
        Guid cookbookId,
        Guid recipeId,
        CancellationToken cancellationToken = default
    ) =>
        ReadAsync(
            householdId,
            c => c.CookbookId == cookbookId && c.RecipeId == recipeId,
            cancellationToken
        );

    public async Task<IReadOnlyDictionary<Guid, int>> CountByRecipeAsync(
        Guid householdId,
        Guid cookbookId,
        CancellationToken cancellationToken = default
    ) =>
        await db.RunInHouseholdAsync(
            householdId,
            () =>
                db
                    .RecipeComments.AsNoTracking()
                    .Where(c => c.HouseholdId == householdId && c.CookbookId == cookbookId)
                    .GroupBy(c => c.RecipeId)
                    .Select(g => new { RecipeId = g.Key, Count = g.Count() })
                    .ToDictionaryAsync(c => c.RecipeId, c => c.Count, cancellationToken),
            cancellationToken
        );

    public Task<IReadOnlyList<Domain.RecipeComments.RecipeComment>> ListForRecipeAsync(
        Guid householdId,
        Guid recipeId,
        CancellationToken cancellationToken = default
    ) => ReadAsync(householdId, c => c.RecipeId == recipeId, cancellationToken);

    public async Task<Domain.RecipeComments.RecipeComment?> FindAsync(
        Guid householdId,
        Guid cookbookId,
        Guid recipeId,
        Guid commentId,
        CancellationToken cancellationToken = default
    ) =>
        (
            await ReadAsync(
                householdId,
                c => c.CookbookId == cookbookId && c.RecipeId == recipeId && c.Id == commentId,
                cancellationToken
            )
        ).SingleOrDefault();

    public Task AddAsync(
        Guid householdId,
        Domain.RecipeComments.RecipeComment comment,
        CancellationToken cancellationToken = default
    ) =>
        db.RunInHouseholdAsync(
            householdId,
            async () =>
            {
                db.RecipeComments.Add(
                    new RecipeComment
                    {
                        HouseholdId = householdId,
                        Id = comment.Id,
                        CookbookId = comment.CookbookId,
                        RecipeId = comment.RecipeId,
                        Text = comment.Text,
                        WrittenBy = comment.WrittenBy,
                        WrittenByHouseholdId = comment.WrittenByHouseholdId,
                        WrittenAt = comment.WrittenAt,
                    }
                );
                return await db.SaveChangesAsync(cancellationToken);
            },
            cancellationToken
        );

    public async Task<bool> RemoveAsync(
        Guid householdId,
        Guid cookbookId,
        Guid recipeId,
        Guid commentId,
        CancellationToken cancellationToken = default
    ) =>
        await db.RunInHouseholdAsync(
            householdId,
            () =>
                db
                    .RecipeComments.Where(c =>
                        c.HouseholdId == householdId
                        && c.CookbookId == cookbookId
                        && c.RecipeId == recipeId
                        && c.Id == commentId
                    )
                    .ExecuteDeleteAsync(cancellationToken),
            cancellationToken
        ) > 0;

    private async Task<IReadOnlyList<Domain.RecipeComments.RecipeComment>> ReadAsync(
        Guid householdId,
        System.Linq.Expressions.Expression<Func<RecipeComment, bool>> where,
        CancellationToken cancellationToken
    ) =>
        [
            .. (
                await db.RunInHouseholdAsync(
                    householdId,
                    () =>
                        db
                            .RecipeComments.AsNoTracking()
                            .Where(c => c.HouseholdId == householdId)
                            .Where(where)
                            .OrderBy(c => c.WrittenAt)
                            .ThenBy(c => c.Id)
                            .ToListAsync(cancellationToken),
                    cancellationToken
                )
            ).Select(c => new Domain.RecipeComments.RecipeComment(
                c.Id,
                c.CookbookId,
                c.RecipeId,
                c.Text,
                c.WrittenBy,
                c.WrittenByHouseholdId,
                c.WrittenAt
            )),
        ];
}
