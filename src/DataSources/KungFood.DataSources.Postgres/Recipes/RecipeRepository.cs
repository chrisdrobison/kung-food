using KungFood.Domain.Recipes;
using KungFood.Repositories;
using Microsoft.EntityFrameworkCore;

namespace KungFood.DataSources.Postgres.Recipes;

internal sealed class RecipeRepository(KungFoodDbContext db) : IRecipeRepository
{
    public async Task<IReadOnlyList<RecipeListing>> ListAsync(
        Guid householdId,
        CancellationToken cancellationToken = default
    ) =>
        [
            .. (
                await db.InHouseholdAsync(
                    householdId,
                    () =>
                        db
                            .Recipes.AsNoTracking()
                            .Where(r => r.HouseholdId == householdId)
                            .Select(r => new RecipeListing(r.Id, r.Title, r.CreatedAt))
                            .ToListAsync(cancellationToken),
                    cancellationToken
                )
            )
                .OrderBy(r => r.Title, StringComparer.InvariantCultureIgnoreCase)
                .ThenBy(r => r.Id),
        ];

    public async Task<Domain.Recipes.Recipe?> FindAsync(
        Guid householdId,
        Guid recipeId,
        CancellationToken cancellationToken = default
    ) =>
        (
            await db.InHouseholdAsync(
                householdId,
                () =>
                    db
                        .Recipes.AsNoTracking()
                        .AsSplitQuery()
                        .Include(r => r.IngredientGroups)
                            .ThenInclude(g => g.Lines)
                        .Include(r => r.StepGroups)
                            .ThenInclude(g => g.Steps)
                        .FirstOrDefaultAsync(
                            r => r.HouseholdId == householdId && r.Id == recipeId,
                            cancellationToken
                        ),
                cancellationToken
            )
        )?.ToDomain();

    public Task AddAsync(
        Guid householdId,
        Domain.Recipes.Recipe recipe,
        CancellationToken cancellationToken = default
    ) =>
        db.InHouseholdAsync(
            householdId,
            async () =>
            {
                db.Recipes.Add(recipe.ToRow(householdId));
                return await db.SaveChangesAsync(cancellationToken);
            },
            cancellationToken
        );
}
