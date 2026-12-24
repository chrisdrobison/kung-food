using KungFood.Domain.Cookbooks;
using KungFood.Domain.Text;
using KungFood.Repositories;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace KungFood.DataSources.Postgres.Cookbooks;

internal sealed class CookbookRepository(KungFoodDbContext db) : ICookbookRepository
{
    public async Task<IReadOnlyList<Domain.Cookbooks.Cookbook>> ListAsync(
        Guid householdId,
        CancellationToken cancellationToken = default
    ) =>
        [
            .. (await ReadCookbooksAsync(householdId, null, cancellationToken))
                .OrderBy(c => c.Name, StringComparer.InvariantCultureIgnoreCase)
                .ThenBy(c => c.Id),
        ];

    public async Task<IReadOnlyList<CookbookMembership>> ListMembershipsAsync(
        Guid householdId,
        CancellationToken cancellationToken = default
    ) =>
        await db.RunInHouseholdAsync(
            householdId,
            () =>
                db
                    .CookbookRecipes.AsNoTracking()
                    .Where(r => r.HouseholdId == householdId)
                    .Select(r => new CookbookMembership(r.RecipeId, r.CookbookId))
                    .ToListAsync(cancellationToken),
            cancellationToken
        );

    public async Task<Domain.Cookbooks.Cookbook?> FindAsync(
        Guid householdId,
        Guid cookbookId,
        CancellationToken cancellationToken = default
    ) => (await ReadCookbooksAsync(householdId, cookbookId, cancellationToken)).SingleOrDefault();

    public Task<Guid?> FindIdByNameKeyAsync(
        Guid householdId,
        string nameKey,
        CancellationToken cancellationToken = default
    ) =>
        db.RunInHouseholdAsync(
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
            await db.RunInHouseholdAsync(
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
                            Colour = cookbook.Colour,
                            CoverRecipeId = cookbook.CoverRecipeId,
                            CreatedAt = cookbook.CreatedAt,
                            UpdatedAt = cookbook.UpdatedAt,
                        }
                    );
                    db.CookbookSections.AddRange(
                        cookbook.Sections.Select(
                            (section, position) =>
                                new CookbookSection
                                {
                                    HouseholdId = householdId,
                                    CookbookId = cookbook.Id,
                                    Id = section.Id,
                                    Name = section.Name,
                                    NameKey = section.NameKey,
                                    Position = position,
                                }
                        )
                    );
                    db.CookbookRecipes.AddRange(
                        cookbook
                            .UnsectionedRecipeIds.Select(id =>
                                (RecipeId: id, SectionId: (Guid?)null)
                            )
                            .Concat(
                                cookbook.Sections.SelectMany(section =>
                                    section.RecipeIds.Select(id =>
                                        (RecipeId: id, SectionId: (Guid?)section.Id)
                                    )
                                )
                            )
                            .Select(
                                (placed, position) =>
                                    new CookbookRecipe
                                    {
                                        HouseholdId = householdId,
                                        CookbookId = cookbook.Id,
                                        RecipeId = placed.RecipeId,
                                        SectionId = placed.SectionId,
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
        catch (DbUpdateException failure) when (IsNameTaken(failure))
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
            return await db.RunInHouseholdAsync(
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
                                        .SetProperty(c => c.Colour, cookbook.Colour)
                                        .SetProperty(c => c.UpdatedAt, cookbook.UpdatedAt),
                                cancellationToken
                            ),
                    cancellationToken
                ) > 0;
        }
        catch (Exception failure) when (IsNameTaken(failure))
        {
            return false;
        }
    }

    public async Task<bool> SetCoverAsync(
        Guid householdId,
        Guid cookbookId,
        Guid? recipeId,
        DateTimeOffset at,
        CancellationToken cancellationToken = default
    ) =>
        await db.RunInHouseholdAsync(
            householdId,
            () =>
                db
                    .Cookbooks.Where(c => c.HouseholdId == householdId && c.Id == cookbookId)
                    .ExecuteUpdateAsync(
                        set =>
                            set.SetProperty(c => c.CoverRecipeId, recipeId)
                                .SetProperty(c => c.UpdatedAt, at),
                        cancellationToken
                    ),
            cancellationToken
        ) > 0;

    public async Task<bool> RemoveAsync(
        Guid householdId,
        Guid cookbookId,
        CancellationToken cancellationToken = default
    ) =>
        await db.RunInHouseholdAsync(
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
        db.RunInHouseholdTransactionAsync(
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

                var (_, rows) = await ReadPlacesAsync(householdId, cookbookId, cancellationToken);
                var added = new CookbookRecipe
                {
                    HouseholdId = householdId,
                    CookbookId = cookbookId,
                    RecipeId = recipeId,
                    AddedAt = addedBy is null ? null : at,
                    AddedBy = addedBy,
                };
                db.CookbookRecipes.Add(added);
                rows.Insert(rows.Count(r => r.SectionId is null), added);
                Renumber(rows);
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
        db.RunInHouseholdTransactionAsync(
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

                var (_, rows) = await ReadPlacesAsync(householdId, cookbookId, cancellationToken);
                Renumber(rows);
                await db.SaveChangesAsync(cancellationToken);
                return await TouchAsync(householdId, cookbookId, at, cancellationToken);
            },
            cancellationToken
        );

    public Task SetOrderAsync(
        Guid householdId,
        Guid cookbookId,
        IReadOnlyList<Guid> unsectionedRecipeIds,
        IReadOnlyList<CookbookSectionOrder> sections,
        DateTimeOffset at,
        CancellationToken cancellationToken = default
    ) =>
        db.RunInHouseholdTransactionAsync(
            householdId,
            async () =>
            {
                if (!await LockAsync(householdId, cookbookId, cancellationToken))
                    return 0;

                var (held, rows) = await ReadPlacesAsync(
                    householdId,
                    cookbookId,
                    cancellationToken
                );
                var rowOf = rows.ToDictionary(r => r.RecipeId);
                var sectionOf = held.ToDictionary(x => x.Id);
                var placed = new HashSet<Guid>();
                List<CookbookRecipe> TakeFrom(IEnumerable<Guid> ids) =>
                    [
                        .. ids.Where(id => rowOf.ContainsKey(id) && placed.Add(id))
                            .Select(id => rowOf[id]),
                    ];

                var given = sections
                    .Where(x => sectionOf.ContainsKey(x.Id))
                    .DistinctBy(x => x.Id)
                    .ToList();
                var inSection = given.ToDictionary(x => x.Id, x => TakeFrom(x.RecipeIds));
                var none = TakeFrom(unsectionedRecipeIds);
                var sectionOrder = given
                    .Select(x => sectionOf[x.Id])
                    .Concat(held.Where(x => !inSection.ContainsKey(x.Id)))
                    .ToList();
                foreach (var x in sectionOrder)
                    inSection.TryAdd(x.Id, []);
                foreach (var row in rows.Where(r => !placed.Contains(r.RecipeId)))
                    (row.SectionId is { } own ? inSection[own] : none).Add(row);

                foreach (var (x, position) in sectionOrder.Select((x, i) => (x, i)))
                    x.Position = position;
                foreach (var row in none)
                    row.SectionId = null;
                foreach (var (id, members) in inSection)
                foreach (var row in members)
                    row.SectionId = id;
                Renumber([.. none, .. sectionOrder.SelectMany(x => inSection[x.Id])]);
                await db.SaveChangesAsync(cancellationToken);
                return await TouchAsync(householdId, cookbookId, at, cancellationToken);
            },
            cancellationToken
        );

    public async Task<CookbookSectionChangeResult> AddSectionAsync(
        Guid householdId,
        Guid cookbookId,
        Domain.Cookbooks.CookbookSection section,
        int limit,
        DateTimeOffset at,
        CancellationToken cancellationToken = default
    )
    {
        try
        {
            return await db.RunInHouseholdTransactionAsync(
                householdId,
                async () =>
                {
                    if (!await LockAsync(householdId, cookbookId, cancellationToken))
                        return CookbookSectionChangeResult.Missing;

                    var count = await db.CookbookSections.CountAsync(
                        x => x.HouseholdId == householdId && x.CookbookId == cookbookId,
                        cancellationToken
                    );
                    if (count >= limit)
                        return CookbookSectionChangeResult.Full;

                    db.CookbookSections.Add(
                        new CookbookSection
                        {
                            HouseholdId = householdId,
                            CookbookId = cookbookId,
                            Id = section.Id,
                            Name = section.Name,
                            NameKey = section.NameKey,
                            Position = count,
                        }
                    );
                    await db.SaveChangesAsync(cancellationToken);
                    await TouchAsync(householdId, cookbookId, at, cancellationToken);
                    return CookbookSectionChangeResult.Changed;
                },
                cancellationToken
            );
        }
        catch (Exception failure) when (IsSectionNameTaken(failure))
        {
            db.ChangeTracker.Clear();
            return CookbookSectionChangeResult.NameTaken;
        }
    }

    public async Task<CookbookSectionChangeResult> AddSuggestedSectionsAsync(
        Guid householdId,
        Guid cookbookId,
        IReadOnlyList<CookbookSectionOrder> into,
        IReadOnlyList<Domain.Cookbooks.CookbookSection> made,
        int limit,
        DateTimeOffset at,
        CancellationToken cancellationToken = default
    )
    {
        try
        {
            return await db.RunInHouseholdTransactionAsync(
                householdId,
                async () =>
                {
                    if (!await LockAsync(householdId, cookbookId, cancellationToken))
                        return CookbookSectionChangeResult.Missing;

                    var (held, rows) = await ReadPlacesAsync(
                        householdId,
                        cookbookId,
                        cancellationToken
                    );
                    var rowOf = rows.ToDictionary(r => r.RecipeId);
                    var named = into.SelectMany(x => x.RecipeIds)
                        .Concat(made.SelectMany(x => x.RecipeIds))
                        .ToList();
                    if (
                        into.Any(x => held.All(h => h.Id != x.Id))
                        || named.Distinct().Count() != named.Count
                        || named.Any(id =>
                            !rowOf.TryGetValue(id, out var row) || row.SectionId != null
                        )
                    )
                        return CookbookSectionChangeResult.Mismatch;
                    if (held.Count + made.Count > limit)
                        return CookbookSectionChangeResult.Full;
                    var keys = held.Select(x => x.NameKey).Concat(made.Select(x => x.NameKey));
                    if (keys.Distinct().Count() != held.Count + made.Count)
                        return CookbookSectionChangeResult.NameTaken;

                    var none = rows.Where(r => r.SectionId is null && !named.Contains(r.RecipeId))
                        .ToList();
                    var members = held.ToDictionary(
                        x => x.Id,
                        x => rows.Where(r => r.SectionId == x.Id).ToList()
                    );
                    foreach (var x in into)
                        members[x.Id].AddRange(x.RecipeIds.Select(id => rowOf[id]));
                    foreach (var (x, position) in made.Select((x, i) => (x, i)))
                    {
                        db.CookbookSections.Add(
                            new CookbookSection
                            {
                                HouseholdId = householdId,
                                CookbookId = cookbookId,
                                Id = x.Id,
                                Name = x.Name,
                                NameKey = x.NameKey,
                                Position = held.Count + position,
                            }
                        );
                        members[x.Id] = [.. x.RecipeIds.Select(id => rowOf[id])];
                    }
                    var order = held.Select(x => x.Id).Concat(made.Select(x => x.Id)).ToList();
                    foreach (var id in order)
                    foreach (var row in members[id])
                        row.SectionId = id;
                    Renumber([.. none, .. order.SelectMany(id => members[id])]);
                    await db.SaveChangesAsync(cancellationToken);
                    await TouchAsync(householdId, cookbookId, at, cancellationToken);
                    return CookbookSectionChangeResult.Changed;
                },
                cancellationToken
            );
        }
        catch (Exception failure) when (IsSectionNameTaken(failure))
        {
            db.ChangeTracker.Clear();
            return CookbookSectionChangeResult.NameTaken;
        }
    }

    public async Task<CookbookSectionChangeResult> RenameSectionAsync(
        Guid householdId,
        Guid cookbookId,
        Guid sectionId,
        string name,
        DateTimeOffset at,
        CancellationToken cancellationToken = default
    )
    {
        try
        {
            return await db.RunInHouseholdTransactionAsync(
                householdId,
                async () =>
                {
                    if (!await LockAsync(householdId, cookbookId, cancellationToken))
                        return CookbookSectionChangeResult.Missing;

                    var renamed = await db
                        .CookbookSections.Where(x =>
                            x.HouseholdId == householdId
                            && x.CookbookId == cookbookId
                            && x.Id == sectionId
                        )
                        .ExecuteUpdateAsync(
                            set =>
                                set.SetProperty(x => x.Name, name)
                                    .SetProperty(x => x.NameKey, TextKey.BuildTextKey(name)),
                            cancellationToken
                        );
                    if (renamed == 0)
                        return CookbookSectionChangeResult.Missing;

                    await TouchAsync(householdId, cookbookId, at, cancellationToken);
                    return CookbookSectionChangeResult.Changed;
                },
                cancellationToken
            );
        }
        catch (Exception failure) when (IsSectionNameTaken(failure))
        {
            return CookbookSectionChangeResult.NameTaken;
        }
    }

    public Task<bool> RemoveSectionAsync(
        Guid householdId,
        Guid cookbookId,
        Guid sectionId,
        DateTimeOffset at,
        CancellationToken cancellationToken = default
    ) =>
        db.RunInHouseholdTransactionAsync(
            householdId,
            async () =>
            {
                if (!await LockAsync(householdId, cookbookId, cancellationToken))
                    return false;

                var (held, rows) = await ReadPlacesAsync(
                    householdId,
                    cookbookId,
                    cancellationToken
                );
                if (held.FirstOrDefault(x => x.Id == sectionId) is not { } gone)
                    return false;

                var moved = rows.Where(r => r.SectionId == sectionId).ToList();
                var rest = rows.Where(r => r.SectionId != sectionId).ToList();
                var none = rest.Where(r => r.SectionId is null).ToList();
                foreach (var row in moved)
                    row.SectionId = null;
                var following = held.Where(x => x.Id != sectionId).ToList();
                foreach (var (x, position) in following.Select((x, i) => (x, i)))
                    x.Position = position;
                Renumber([.. none, .. moved, .. rest.Where(r => r.SectionId is not null)]);
                await db.SaveChangesAsync(cancellationToken);
                await db
                    .CookbookSections.Where(x =>
                        x.HouseholdId == householdId
                        && x.CookbookId == cookbookId
                        && x.Id == gone.Id
                    )
                    .ExecuteDeleteAsync(cancellationToken);
                await TouchAsync(householdId, cookbookId, at, cancellationToken);
                return true;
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
                await db.RunInHouseholdAsync(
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

    /// <summary>Reads the household's cookbooks, or only the one with <paramref name="cookbookId"/>, in three queries either way.</summary>
    private Task<List<Domain.Cookbooks.Cookbook>> ReadCookbooksAsync(
        Guid householdId,
        Guid? cookbookId,
        CancellationToken cancellationToken
    ) =>
        db.RunInHouseholdAsync(
            householdId,
            async () =>
            {
                var found = await db
                    .Cookbooks.AsNoTracking()
                    .Where(c =>
                        c.HouseholdId == householdId && (cookbookId == null || c.Id == cookbookId)
                    )
                    .ToListAsync(cancellationToken);
                if (found.Count == 0)
                    return [];

                var sections = (
                    await db
                        .CookbookSections.AsNoTracking()
                        .Where(x =>
                            x.HouseholdId == householdId
                            && (cookbookId == null || x.CookbookId == cookbookId)
                        )
                        .OrderBy(x => x.Position)
                        .ThenBy(x => x.Id)
                        .ToListAsync(cancellationToken)
                ).ToLookup(x => x.CookbookId);
                var placed = (
                    await db
                        .CookbookRecipes.AsNoTracking()
                        .Where(r =>
                            r.HouseholdId == householdId
                            && (cookbookId == null || r.CookbookId == cookbookId)
                        )
                        .OrderBy(r => r.Position)
                        .ThenBy(r => r.RecipeId)
                        .Select(r => new
                        {
                            r.CookbookId,
                            r.RecipeId,
                            r.SectionId,
                        })
                        .ToListAsync(cancellationToken)
                ).ToLookup(r => (r.CookbookId, r.SectionId), r => r.RecipeId);
                return found
                    .Select(row => new Domain.Cookbooks.Cookbook(
                        row.Id,
                        row.Name,
                        row.Description,
                        row.CreatedAt,
                        row.UpdatedAt,
                        [.. placed[(row.Id, null)]],
                        [
                            .. sections[row.Id]
                                .Select(x => new Domain.Cookbooks.CookbookSection(
                                    x.Id,
                                    x.Name,
                                    [.. placed[(row.Id, x.Id)]]
                                )),
                        ]
                    )
                    {
                        Colour = row.Colour,
                        CoverRecipeId = row.CoverRecipeId,
                    })
                    .ToList();
            },
            cancellationToken
        );

    /// <summary>Locks the cookbook row until the transaction ends; false when it is gone.</summary>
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

    /// <summary>Reads sections by position and recipes in the cookbook's whole order.</summary>
    private async Task<(List<CookbookSection> Sections, List<CookbookRecipe> Rows)> ReadPlacesAsync(
        Guid householdId,
        Guid cookbookId,
        CancellationToken cancellationToken
    )
    {
        var sections = await db
            .CookbookSections.Where(x => x.HouseholdId == householdId && x.CookbookId == cookbookId)
            .OrderBy(x => x.Position)
            .ThenBy(x => x.Id)
            .ToListAsync(cancellationToken);
        var rank = sections.Select((x, i) => (x.Id, i)).ToDictionary(p => p.Id, p => p.i);
        var rows = (
            await db
                .CookbookRecipes.Where(r =>
                    r.HouseholdId == householdId && r.CookbookId == cookbookId
                )
                .ToListAsync(cancellationToken)
        )
            .OrderBy(r => r.SectionId is { } id ? rank[id] : -1)
            .ThenBy(r => r.Position)
            .ThenBy(r => r.RecipeId)
            .ToList();
        return (sections, rows);
    }

    private static void Renumber(IEnumerable<CookbookRecipe> inOrder)
    {
        var position = 0;
        foreach (var row in inOrder)
            row.Position = position++;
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

    private static bool IsSectionNameTaken(Exception failure) =>
        (failure.InnerException ?? failure)
            is PostgresException
            {
                SqlState: PostgresErrorCodes.UniqueViolation,
                ConstraintName: CookbookEntityNames.SectionNameIndex,
            };

    private static bool IsNameTaken(Exception failure) =>
        (failure.InnerException ?? failure)
            is PostgresException
            {
                SqlState: PostgresErrorCodes.UniqueViolation,
                ConstraintName: CookbookEntityNames.NameIndex,
            };
}
