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

    public async Task<IReadOnlyList<RecipeFingerprint>> ListFingerprintsAsync(
        Guid householdId,
        int limit,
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
                            .OrderByDescending(r => r.CreatedAt)
                            .ThenBy(r => r.Id)
                            .Take(limit)
                            .Select(r => new
                            {
                                r.Id,
                                r.Title,
                                r.ProvenanceSourceUrl,
                                Foods = r
                                    .IngredientGroups.SelectMany(g => g.Lines)
                                    .Select(l => l.Food)
                                    .ToList(),
                            })
                            .ToListAsync(cancellationToken),
                    cancellationToken
                )
            ).Select(r => new RecipeFingerprint(
                r.Id,
                r.Title,
                Uri.TryCreate(r.ProvenanceSourceUrl, UriKind.Absolute, out var url) ? url : null,
                [.. r.Foods.OfType<string>()]
            )),
        ];

    public Task<bool> ExistsAsync(
        Guid householdId,
        Guid recipeId,
        CancellationToken cancellationToken = default
    ) =>
        db.InHouseholdAsync(
            householdId,
            () =>
                db
                    .Recipes.AsNoTracking()
                    .AnyAsync(
                        r => r.HouseholdId == householdId && r.Id == recipeId,
                        cancellationToken
                    ),
            cancellationToken
        );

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
                                .ThenInclude(s => s.Links)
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
        Guid savedBy,
        CancellationToken cancellationToken = default
    ) =>
        db.InHouseholdAsync(
            householdId,
            async () =>
            {
                db.Recipes.Add(recipe.ToRow(householdId));
                db.RecipeVersions.Add(recipe.ToVersion(householdId, savedBy));
                return await db.SaveChangesAsync(cancellationToken);
            },
            cancellationToken
        );

    public Task<bool> ReplaceAsync(
        Guid householdId,
        Domain.Recipes.Recipe recipe,
        int expectedVersion,
        Guid savedBy,
        CancellationToken cancellationToken = default
    ) =>
        db.InHouseholdAsync(
            householdId,
            async () =>
            {
                var row = recipe.ToRow(householdId);
                var claimed = await db
                    .Recipes.Where(r =>
                        r.HouseholdId == householdId
                        && r.Id == recipe.Id
                        && r.Version == expectedVersion
                    )
                    .ExecuteUpdateAsync(
                        set =>
                            set.SetProperty(r => r.Title, recipe.Title)
                                .SetProperty(r => r.UpdatedAt, recipe.UpdatedAt)
                                .SetProperty(r => r.Version, recipe.Version)
                                .SetProperty(r => r.YieldNumerator, row.YieldNumerator)
                                .SetProperty(r => r.YieldDenominator, row.YieldDenominator)
                                .SetProperty(r => r.YieldNumeratorTo, row.YieldNumeratorTo)
                                .SetProperty(r => r.YieldDenominatorTo, row.YieldDenominatorTo)
                                .SetProperty(r => r.YieldUnit, row.YieldUnit)
                                .SetProperty(r => r.PrepMinutes, row.PrepMinutes)
                                .SetProperty(r => r.CookMinutes, row.CookMinutes)
                                .SetProperty(r => r.TotalMinutes, row.TotalMinutes)
                                .SetProperty(r => r.Notes, row.Notes),
                        cancellationToken
                    );
                if (claimed == 0)
                    return false;

                await ReplaceIngredientsAsync(householdId, recipe, cancellationToken);
                await ReplaceStepsAsync(householdId, recipe, cancellationToken);
                db.RecipeVersions.Add(recipe.ToVersion(householdId, savedBy));
                await db.SaveChangesAsync(cancellationToken);
                return true;
            },
            cancellationToken
        );

    public async Task<bool> RemoveAsync(
        Guid householdId,
        Guid recipeId,
        CancellationToken cancellationToken = default
    ) =>
        await db.InHouseholdAsync(
            householdId,
            () =>
                db
                    .Recipes.Where(r => r.HouseholdId == householdId && r.Id == recipeId)
                    .ExecuteDeleteAsync(cancellationToken),
            cancellationToken
        ) > 0;

    public async Task<IReadOnlyList<RecipeSave>> ListVersionsAsync(
        Guid householdId,
        Guid recipeId,
        CancellationToken cancellationToken = default
    ) =>
        await db.InHouseholdAsync<IReadOnlyList<RecipeSave>>(
            householdId,
            async () =>
                await db
                    .RecipeVersions.AsNoTracking()
                    .Where(v => v.HouseholdId == householdId && v.RecipeId == recipeId)
                    .OrderByDescending(v => v.Version)
                    .Select(v => new RecipeSave(v.Version, v.SavedBy, v.SavedAt))
                    .ToListAsync(cancellationToken),
            cancellationToken
        );

    public async Task<Domain.Recipes.Recipe?> FindVersionAsync(
        Guid householdId,
        Guid recipeId,
        int version,
        CancellationToken cancellationToken = default
    ) =>
        (
            await db.InHouseholdAsync(
                householdId,
                () =>
                    db
                        .RecipeVersions.AsNoTracking()
                        .FirstOrDefaultAsync(
                            v =>
                                v.HouseholdId == householdId
                                && v.RecipeId == recipeId
                                && v.Version == version,
                            cancellationToken
                        ),
                cancellationToken
            )
        )?.ToRecipe();

    private async Task ReplaceIngredientsAsync(
        Guid householdId,
        Domain.Recipes.Recipe recipe,
        CancellationToken cancellationToken
    )
    {
        var groups = await db.Set<IngredientGroup>()
            .Include(g => g.Lines)
            .Where(g => g.HouseholdId == householdId && g.RecipeId == recipe.Id)
            .ToListAsync(cancellationToken);
        var groupsById = groups.ToDictionary(g => g.Id);
        var linesById = groups.SelectMany(g => g.Lines).ToDictionary(l => l.Id);
        var keptGroups = recipe.IngredientGroups.Select(g => g.Id).ToHashSet();
        var keptLines = recipe
            .IngredientGroups.SelectMany(g => g.Lines)
            .Select(l => l.Id)
            .ToHashSet();

        foreach (var (group, position) in recipe.IngredientGroups.Select((g, p) => (g, p)))
        {
            var groupRow = group.ToRow(householdId, recipe.Id, position);
            if (groupsById.TryGetValue(group.Id, out var kept))
                db.Entry(kept).CurrentValues.SetValues(groupRow);
            else
                db.Add(groupRow);

            foreach (var (line, linePosition) in group.Lines.Select((l, p) => (l, p)))
            {
                var lineRow = line.ToRow(householdId, group.Id, linePosition);
                if (linesById.TryGetValue(line.Id, out var keptLine))
                    db.Entry(keptLine).CurrentValues.SetValues(lineRow);
                else
                    db.Add(lineRow);
            }
        }

        db.ChangeTracker.DetectChanges();
        db.RemoveRange(linesById.Values.Where(l => !keptLines.Contains(l.Id)));
        db.RemoveRange(groups.Where(g => !keptGroups.Contains(g.Id)));
    }

    private async Task ReplaceStepsAsync(
        Guid householdId,
        Domain.Recipes.Recipe recipe,
        CancellationToken cancellationToken
    )
    {
        var groups = await db.Set<StepGroup>()
            .Include(g => g.Steps)
            .Where(g => g.HouseholdId == householdId && g.RecipeId == recipe.Id)
            .ToListAsync(cancellationToken);
        var groupsById = groups.ToDictionary(g => g.Id);
        var stepsById = groups.SelectMany(g => g.Steps).ToDictionary(s => s.Id);
        var keptGroups = recipe.StepGroups.Select(g => g.Id).ToHashSet();
        var keptSteps = recipe.StepGroups.SelectMany(g => g.Steps).Select(s => s.Id).ToHashSet();

        var existingSteps = stepsById.Keys.ToList();
        await db.Set<StepIngredientLink>()
            .Where(l => l.HouseholdId == householdId && existingSteps.Contains(l.StepId))
            .ExecuteDeleteAsync(cancellationToken);
        foreach (var gone in db.ChangeTracker.Entries<StepIngredientLink>().ToList())
            gone.State = EntityState.Detached;

        foreach (var (group, position) in recipe.StepGroups.Select((g, p) => (g, p)))
        {
            var groupRow = group.ToRow(householdId, recipe.Id, position);
            if (groupsById.TryGetValue(group.Id, out var kept))
                db.Entry(kept).CurrentValues.SetValues(groupRow);
            else
                db.Add(groupRow);

            foreach (var (step, stepPosition) in group.Steps.Select((s, p) => (s, p)))
            {
                var stepRow = step.ToRow(householdId, group.Id, stepPosition);
                if (stepsById.TryGetValue(step.Id, out var keptStep))
                {
                    db.Entry(keptStep).CurrentValues.SetValues(stepRow);
                    db.AddRange(stepRow.Links);
                }
                else
                    db.Add(stepRow);
            }
        }

        db.ChangeTracker.DetectChanges();
        db.RemoveRange(stepsById.Values.Where(s => !keptSteps.Contains(s.Id)));
        db.RemoveRange(groups.Where(g => !keptGroups.Contains(g.Id)));
    }
}
