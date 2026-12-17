using KungFood.Domain.Cookbooks;
using KungFood.Repositories;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace KungFood.DataSources.Postgres.Cookbooks;

internal sealed class CookbookRepository(KungFoodDbContext db) : ICookbookRepository
{
    public async Task<IReadOnlyList<CookbookListing>> ListAsync(
        Guid householdId,
        CancellationToken cancellationToken = default
    ) =>
        [
            .. (
                await db.InHouseholdAsync(
                    householdId,
                    () =>
                        db
                            .Cookbooks.AsNoTracking()
                            .Where(c => c.HouseholdId == householdId)
                            .Select(c => new CookbookListing(
                                c.Id,
                                c.Name,
                                c.Description,
                                db.CookbookRecipes.Count(r =>
                                    r.HouseholdId == householdId && r.CookbookId == c.Id
                                )
                            ))
                            .ToListAsync(cancellationToken),
                    cancellationToken
                )
            )
                .OrderBy(c => c.Name, StringComparer.InvariantCultureIgnoreCase)
                .ThenBy(c => c.Id),
        ];

    public Task<Domain.Cookbooks.Cookbook?> FindAsync(
        Guid householdId,
        Guid cookbookId,
        CancellationToken cancellationToken = default
    ) =>
        db.InHouseholdAsync(
            householdId,
            async () =>
            {
                var row = await db
                    .Cookbooks.AsNoTracking()
                    .FirstOrDefaultAsync(
                        c => c.HouseholdId == householdId && c.Id == cookbookId,
                        cancellationToken
                    );
                if (row is null)
                    return null;

                var recipeIds = await db
                    .CookbookRecipes.AsNoTracking()
                    .Where(r => r.HouseholdId == householdId && r.CookbookId == cookbookId)
                    .OrderBy(r => r.Position)
                    .ThenBy(r => r.RecipeId)
                    .Select(r => r.RecipeId)
                    .ToListAsync(cancellationToken);
                return (Domain.Cookbooks.Cookbook?)
                    new Domain.Cookbooks.Cookbook(
                        row.Id,
                        row.Name,
                        row.Description,
                        row.CreatedAt,
                        row.UpdatedAt,
                        recipeIds
                    );
            },
            cancellationToken
        );

    public Task<Guid?> FindIdByNameKeyAsync(
        Guid householdId,
        string nameKey,
        CancellationToken cancellationToken = default
    ) =>
        db.InHouseholdAsync(
            householdId,
            () =>
                db
                    .Cookbooks.AsNoTracking()
                    .Where(c => c.HouseholdId == householdId && c.NameKey == nameKey)
                    .Select(c => (Guid?)c.Id)
                    .FirstOrDefaultAsync(cancellationToken),
            cancellationToken
        );

    public async Task<bool> AddAsync(
        Guid householdId,
        Domain.Cookbooks.Cookbook cookbook,
        CancellationToken cancellationToken = default
    )
    {
        try
        {
            await db.InHouseholdAsync(
                householdId,
                () =>
                {
                    db.Cookbooks.Add(
                        new Cookbook
                        {
                            HouseholdId = householdId,
                            Id = cookbook.Id,
                            Name = cookbook.Name,
                            NameKey = cookbook.NameKey,
                            Description = cookbook.Description,
                            CreatedAt = cookbook.CreatedAt,
                            UpdatedAt = cookbook.UpdatedAt,
                        }
                    );
                    db.CookbookRecipes.AddRange(
                        cookbook.RecipeIds.Select(
                            (recipeId, position) =>
                                new CookbookRecipe
                                {
                                    HouseholdId = householdId,
                                    CookbookId = cookbook.Id,
                                    RecipeId = recipeId,
                                    Position = position,
                                }
                        )
                    );
                    return db.SaveChangesAsync(cancellationToken);
                },
                cancellationToken
            );
            return true;
        }
        catch (DbUpdateException failure) when (NameTaken(failure))
        {
            db.ChangeTracker.Clear();
            return false;
        }
    }

    public async Task<bool> UpdateDetailsAsync(
        Guid householdId,
        Domain.Cookbooks.Cookbook cookbook,
        CancellationToken cancellationToken = default
    )
    {
        try
        {
            return await db.InHouseholdAsync(
                    householdId,
                    () =>
                        db
                            .Cookbooks.Where(c =>
                                c.HouseholdId == householdId && c.Id == cookbook.Id
                            )
                            .ExecuteUpdateAsync(
                                set =>
                                    set.SetProperty(c => c.Name, cookbook.Name)
                                        .SetProperty(c => c.NameKey, cookbook.NameKey)
                                        .SetProperty(c => c.Description, cookbook.Description)
                                        .SetProperty(c => c.UpdatedAt, cookbook.UpdatedAt),
                                cancellationToken
                            ),
                    cancellationToken
                ) > 0;
        }
        catch (Exception failure) when (NameTaken(failure))
        {
            return false;
        }
    }

    public async Task<bool> RemoveAsync(
        Guid householdId,
        Guid cookbookId,
        CancellationToken cancellationToken = default
    ) =>
        await db.InHouseholdAsync(
            householdId,
            () =>
                db
                    .Cookbooks.Where(c => c.HouseholdId == householdId && c.Id == cookbookId)
                    .ExecuteDeleteAsync(cancellationToken),
            cancellationToken
        ) > 0;

    public Task AddRecipeAsync(
        Guid householdId,
        Guid cookbookId,
        Guid recipeId,
        DateTimeOffset at,
        Guid? addedBy = null,
        CancellationToken cancellationToken = default
    ) =>
        db.InHouseholdTransactionAsync(
            householdId,
            async () =>
            {
                if (
                    !await LockAsync(householdId, cookbookId, cancellationToken)
                    || !await db.Recipes.AnyAsync(
                        r => r.HouseholdId == householdId && r.Id == recipeId,
                        cancellationToken
                    )
                    || await db.CookbookRecipes.AnyAsync(
                        r =>
                            r.HouseholdId == householdId
                            && r.CookbookId == cookbookId
                            && r.RecipeId == recipeId,
                        cancellationToken
                    )
                )
                    return 0;

                db.CookbookRecipes.Add(
                    new CookbookRecipe
                    {
                        HouseholdId = householdId,
                        CookbookId = cookbookId,
                        RecipeId = recipeId,
                        Position =
                            (
                                await db
                                    .CookbookRecipes.Where(r =>
                                        r.HouseholdId == householdId && r.CookbookId == cookbookId
                                    )
                                    .MaxAsync(r => (int?)r.Position, cancellationToken)
                                ?? -1
                            ) + 1,
                        AddedAt = addedBy is null ? null : at,
                        AddedBy = addedBy,
                    }
                );
                await db.SaveChangesAsync(cancellationToken);
                return await TouchAsync(householdId, cookbookId, at, cancellationToken);
            },
            cancellationToken
        );

    public Task RemoveRecipeAsync(
        Guid householdId,
        Guid cookbookId,
        Guid recipeId,
        DateTimeOffset at,
        CancellationToken cancellationToken = default
    ) =>
        db.InHouseholdTransactionAsync(
            householdId,
            async () =>
            {
                if (!await LockAsync(householdId, cookbookId, cancellationToken))
                    return 0;

                var removed = await db
                    .CookbookRecipes.Where(r =>
                        r.HouseholdId == householdId
                        && r.CookbookId == cookbookId
                        && r.RecipeId == recipeId
                    )
                    .ExecuteDeleteAsync(cancellationToken);
                if (removed == 0)
                    return 0;

                var remaining = await db
                    .CookbookRecipes.Where(r =>
                        r.HouseholdId == householdId && r.CookbookId == cookbookId
                    )
                    .OrderBy(r => r.Position)
                    .ThenBy(r => r.RecipeId)
                    .ToListAsync(cancellationToken);
                for (var position = 0; position < remaining.Count; position++)
                    remaining[position].Position = position;
                await db.SaveChangesAsync(cancellationToken);
                return await TouchAsync(householdId, cookbookId, at, cancellationToken);
            },
            cancellationToken
        );

    public Task SetOrderAsync(
        Guid householdId,
        Guid cookbookId,
        IReadOnlyList<Guid> recipeIds,
        DateTimeOffset at,
        CancellationToken cancellationToken = default
    ) =>
        db.InHouseholdTransactionAsync(
            householdId,
            async () =>
            {
                if (!await LockAsync(householdId, cookbookId, cancellationToken))
                    return 0;

                var rows = await db
                    .CookbookRecipes.Where(r =>
                        r.HouseholdId == householdId && r.CookbookId == cookbookId
                    )
                    .ToListAsync(cancellationToken);
                var placed = recipeIds
                    .Select((id, position) => (id, position))
                    .ToDictionary(p => p.id, p => p.position);
                var next = recipeIds.Count;
                foreach (
                    var row in rows.OrderBy(r => placed.ContainsKey(r.RecipeId) ? 0 : 1)
                        .ThenBy(r => r.Position)
                        .ThenBy(r => r.RecipeId)
                )
                    row.Position = placed.TryGetValue(row.RecipeId, out var place) ? place : next++;
                await db.SaveChangesAsync(cancellationToken);
                return await TouchAsync(householdId, cookbookId, at, cancellationToken);
            },
            cancellationToken
        );

    public async Task<IReadOnlyList<CookbookRef>> ListForRecipeAsync(
        Guid householdId,
        Guid recipeId,
        CancellationToken cancellationToken = default
    ) =>
        [
            .. (
                await db.InHouseholdAsync(
                    householdId,
                    () =>
                        (
                            from placed in db.CookbookRecipes.AsNoTracking()
                            join cookbook in db.Cookbooks.AsNoTracking()
                                on new { placed.HouseholdId, Id = placed.CookbookId } equals new
                                {
                                    cookbook.HouseholdId,
                                    cookbook.Id,
                                }
                            where placed.HouseholdId == householdId && placed.RecipeId == recipeId
                            select new CookbookRef(cookbook.Id, cookbook.Name)
                        ).ToListAsync(cancellationToken),
                    cancellationToken
                )
            )
                .OrderBy(c => c.Name, StringComparer.InvariantCultureIgnoreCase)
                .ThenBy(c => c.Id),
        ];

    // Holds the cookbook row until the transaction ends, so two changes to one cookbook's places take turns.
    private async Task<bool> LockAsync(
        Guid householdId,
        Guid cookbookId,
        CancellationToken cancellationToken
    )
    {
        await db.Database.ExecuteSqlAsync(
            $"""SELECT 1 FROM "Cookbooks" WHERE "HouseholdId" = {householdId} AND "Id" = {cookbookId} FOR UPDATE""",
            cancellationToken
        );
        return await db.Cookbooks.AnyAsync(
            c => c.HouseholdId == householdId && c.Id == cookbookId,
            cancellationToken
        );
    }

    private Task<int> TouchAsync(
        Guid householdId,
        Guid cookbookId,
        DateTimeOffset at,
        CancellationToken cancellationToken
    ) =>
        db
            .Cookbooks.Where(c => c.HouseholdId == householdId && c.Id == cookbookId)
            .ExecuteUpdateAsync(set => set.SetProperty(c => c.UpdatedAt, at), cancellationToken);

    private static bool NameTaken(Exception failure) =>
        (failure.InnerException ?? failure)
            is PostgresException
            {
                SqlState: PostgresErrorCodes.UniqueViolation,
                ConstraintName: CookbookEntityNames.NameIndex,
            };
}
