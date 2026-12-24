using KungFood.Domain.Cookbooks;
using KungFood.Repositories;
using Microsoft.EntityFrameworkCore;

namespace KungFood.DataSources.Postgres.Cookbooks;

internal sealed class DifferentRecipesRepository(KungFoodDbContext db) : IDifferentRecipesRepository
{
    public async Task<IReadOnlySet<RecipePair>> ListAmongAsync(
        Guid householdId,
        IReadOnlyCollection<Guid> recipeIds,
        CancellationToken cancellationToken = default
    )
    {
        var asked = recipeIds.ToArray();
        var rows = await db.RunInHouseholdAsync(
            householdId,
            () => SelectAmong(householdId, asked).AsNoTracking().ToListAsync(cancellationToken),
            cancellationToken
        );
        return rows.Select(p => new RecipePair(p.FirstRecipeId, p.SecondRecipeId)).ToHashSet();
    }

    public async Task RememberAllAsync(
        Guid householdId,
        IReadOnlyCollection<Guid> recipeIds,
        CancellationToken cancellationToken = default
    )
    {
        var asked = recipeIds.ToArray();
        // FOR KEY SHARE leaves out a recipe deleted meanwhile instead of failing its foreign key.
        await db.RunInHouseholdAsync(
            householdId,
            () =>
                db.Database.ExecuteSqlAsync(
                    $"""
                    INSERT INTO "DifferentRecipes" ("HouseholdId", "FirstRecipeId", "SecondRecipeId")
                    SELECT a."HouseholdId", a."Id", b."Id"
                    FROM "Recipes" a
                    JOIN "Recipes" b ON b."HouseholdId" = a."HouseholdId" AND a."Id" < b."Id"
                    WHERE a."HouseholdId" = {householdId} AND a."Id" = ANY({asked}) AND b."Id" = ANY({asked})
                    ORDER BY a."Id", b."Id"
                    FOR KEY SHARE OF a, b
                    ON CONFLICT DO NOTHING
                    """,
                    cancellationToken
                ),
            cancellationToken
        );
    }

    public async Task ForgetAllAsync(
        Guid householdId,
        IReadOnlyCollection<Guid> recipeIds,
        CancellationToken cancellationToken = default
    )
    {
        var asked = recipeIds.ToArray();
        await db.RunInHouseholdAsync(
            householdId,
            () => SelectAmong(householdId, asked).ExecuteDeleteAsync(cancellationToken),
            cancellationToken
        );
    }

    private IQueryable<DifferentRecipePair> SelectAmong(Guid householdId, Guid[] recipeIds) =>
        db.DifferentRecipes.Where(p =>
            p.HouseholdId == householdId
            && recipeIds.Contains(p.FirstRecipeId)
            && recipeIds.Contains(p.SecondRecipeId)
        );
}
