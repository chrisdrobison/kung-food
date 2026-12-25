using KungFood.Domain.Recipes;
using KungFood.Repositories;
using Microsoft.EntityFrameworkCore;

namespace KungFood.DataSources.Postgres.Recipes;

internal sealed class RecipeRepository(KungFoodDbContext db, IFoodCatalogue foods)
    : IRecipeRepository
{
    /// <summary>Lists recipes that carry every given tag key.</summary>
    public async Task<IReadOnlyList<RecipeListing>> ListAsync(
        Guid householdId,
        IReadOnlyList<string>? tagKeys = null,
        Guid? cookbookId = null,
        CancellationToken cancellationToken = default
    )
    {
        var keys = tagKeys is null ? [] : tagKeys.ToArray();
        return
        [
            .. (
                await db.RunInHouseholdAsync(
                    householdId,
                    () =>
                        db
                            .Database.SqlQuery<RecipeListRow>(
                                $"""
                                SELECT r."Id", r."Title", r."CreatedAt", r."Tags", r."TotalMinutes", r."PrepMinutes", r."CookMinutes",
                                       r."YieldNumerator", r."YieldDenominator", r."YieldNumeratorTo", r."YieldDenominatorTo", r."YieldUnit"
                                FROM "Recipes" r
                                WHERE r."HouseholdId" = {householdId}
                                  AND r."TagKeys" @> {keys}::text[]
                                  AND ({cookbookId}::uuid IS NULL OR EXISTS (
                                      SELECT 1 FROM "CookbookRecipes" c
                                      WHERE c."HouseholdId" = r."HouseholdId"
                                        AND c."CookbookId" = {cookbookId} AND c."RecipeId" = r."Id"))
                                """
                            )
                            .ToListAsync(cancellationToken),
                    cancellationToken
                )
            )
                .Select(r => new RecipeListing(
                    r.Id,
                    r.Title,
                    r.CreatedAt,
                    Tags: r.Tags,
                    TotalMinutes: r.TotalMinutes,
                    PrepMinutes: r.PrepMinutes,
                    CookMinutes: r.CookMinutes,
                    Yield: RecipeMapping.ToYield(
                        r.YieldNumerator,
                        r.YieldDenominator,
                        r.YieldNumeratorTo,
                        r.YieldDenominatorTo,
                        r.YieldUnit
                    )
                ))
                .OrderBy(r => r.Title, StringComparer.InvariantCultureIgnoreCase)
                .ThenBy(r => r.Id),
        ];
    }

    public async Task<IReadOnlyDictionary<Guid, Guid>> ListNewestCopyIdsAsync(
        Guid householdId,
        IReadOnlyCollection<Guid> originalRecipeIds,
        CancellationToken cancellationToken = default
    )
    {
        if (originalRecipeIds.Count == 0)
            return new Dictionary<Guid, Guid>();
        var asked = originalRecipeIds.ToArray();
        var copies = await db.RunInHouseholdAsync(
            householdId,
            () =>
                db
                    .Recipes.AsNoTracking()
                    .Where(r =>
                        r.HouseholdId == householdId
                        && r.CopiedFromRecipeId != null
                        && asked.Contains(r.CopiedFromRecipeId.Value)
                    )
                    .Select(r => new
                    {
                        Original = r.CopiedFromRecipeId!.Value,
                        r.Id,
                        r.CreatedAt,
                    })
                    .ToListAsync(cancellationToken),
            cancellationToken
        );
        return copies
            .GroupBy(c => c.Original)
            .ToDictionary(g => g.Key, g => g.OrderBy(c => c.CreatedAt).ThenBy(c => c.Id).Last().Id);
    }

    public async Task<IReadOnlyDictionary<Guid, string>> ListTitlesByIdsAsync(
        Guid householdId,
        IReadOnlyCollection<Guid> recipeIds,
        CancellationToken cancellationToken = default
    )
    {
        if (recipeIds.Count == 0)
            return new Dictionary<Guid, string>();
        var asked = recipeIds.ToArray();
        return await db.RunInHouseholdAsync(
            householdId,
            () =>
                db
                    .Recipes.AsNoTracking()
                    .Where(r => r.HouseholdId == householdId && asked.Contains(r.Id))
                    .ToDictionaryAsync(r => r.Id, r => r.Title, cancellationToken),
            cancellationToken
        );
    }

    public async Task<IReadOnlyList<RecipeTagCount>> ListTagsAsync(
        Guid householdId,
        CancellationToken cancellationToken = default
    ) =>
        [
            .. (
                await db.RunInHouseholdAsync(
                    householdId,
                    () =>
                        db
                            .Database.SqlQuery<RecipeTagRow>(
                                $"""
                                SELECT (array_agg(k.label ORDER BY r."CreatedAt" DESC, r."Id"))[1] AS "Label",
                                       count(*)::int AS "Count"
                                FROM "Recipes" r
                                CROSS JOIN LATERAL unnest(r."TagKeys", r."Tags") AS k(key, label)
                                WHERE r."HouseholdId" = {householdId}
                                GROUP BY k.key
                                """
                            )
                            .ToListAsync(cancellationToken),
                    cancellationToken
                )
            )
                .Select(t => new RecipeTagCount(t.Label, t.Count))
                .OrderByDescending(t => t.Count)
                .ThenBy(t => t.Label, StringComparer.InvariantCultureIgnoreCase)
                .ThenBy(t => t.Label, StringComparer.Ordinal),
        ];

    private const string WordSimilarity = "0.6";

    /// <summary>
    /// Finds recipes by full text, or by a word that nearly spells one in the title or lines; a quote or a minus term makes it exact.
    /// Best first: full-text rank, then similarity with the title above the lines, then newest.
    /// </summary>
    public async Task<IReadOnlyList<RecipeListing>> SearchAsync(
        Guid householdId,
        string text,
        int limit,
        IReadOnlyList<string>? tagKeys = null,
        Guid? cookbookId = null,
        CancellationToken cancellationToken = default
    ) =>
        [
            .. (
                await db.RunInHouseholdTransactionAsync(
                    householdId,
                    async () =>
                    {
                        var keys = tagKeys is null ? [] : tagKeys.ToArray();
                        await db.Database.ExecuteSqlAsync(
                            $"SELECT set_config('pg_trgm.word_similarity_threshold', {WordSimilarity}, true)",
                            cancellationToken
                        );
                        return await db
                            .Database.SqlQuery<RecipeSearchHit>(
                                $"""
                                WITH q AS (
                                    SELECT websearch_to_tsquery('english', unaccent({text})) AS ts,
                                           CASE WHEN {text} ~ '(^|\s)-\S|"' THEN NULL
                                                ELSE lower(unaccent({text})) END AS plain
                                ),
                                hits AS (
                                    SELECT d."HouseholdId", d."RecipeId", d."Title" AS plain_title,
                                           ts_rank_cd(d."Vector" || d."FoodVector", q.ts, 32) AS fts_rank,
                                           greatest(
                                               coalesce(word_similarity(q.plain, d."Title"), 0),
                                               0.8 * coalesce(word_similarity(q.plain, d."Text"), 0),
                                               0.8 * coalesce(word_similarity(q.plain, d."FoodText"), 0)) AS fuzzy,
                                           r."CreatedAt", r."Id"
                                    FROM "RecipeSearch" d
                                    CROSS JOIN q
                                    JOIN "Recipes" r ON r."HouseholdId" = d."HouseholdId" AND r."Id" = d."RecipeId"
                                    WHERE d."HouseholdId" = {householdId}
                                      AND r."TagKeys" @> {keys}::text[]
                                      AND ({cookbookId}::uuid IS NULL OR EXISTS (
                                          SELECT 1 FROM "CookbookRecipes" c
                                          WHERE c."HouseholdId" = r."HouseholdId"
                                            AND c."CookbookId" = {cookbookId} AND c."RecipeId" = r."Id"))
                                      AND (d."Vector" @@ q.ts OR d."FoodVector" @@ q.ts
                                           OR q.plain <% d."Text" OR q.plain <% d."FoodText")
                                    ORDER BY fts_rank DESC, fuzzy DESC, r."CreatedAt" DESC, r."Id"
                                    LIMIT {limit}
                                )
                                SELECT h."Id" AS "Id", r."Title" AS "Title", h."CreatedAt" AS "CreatedAt", r."Tags" AS "Tags",
                                       r."TotalMinutes" AS "TotalMinutes", r."PrepMinutes" AS "PrepMinutes",
                                       r."CookMinutes" AS "CookMinutes",
                                       CASE WHEN title.hit THEN NULL
                                            WHEN tag.found IS NOT NULL THEN 'Tag'
                                            WHEN line.found IS NOT NULL OR food.found IS NOT NULL THEN 'Ingredient'
                                            WHEN note.found IS NOT NULL THEN 'Note'
                                            WHEN step.found IS NOT NULL THEN 'Step' END AS "MatchKind",
                                       CASE WHEN title.hit THEN NULL
                                            ELSE coalesce(tag.found, line.found, food.found, note.found, step.found) END AS "MatchText"
                                FROM hits h
                                CROSS JOIN q
                                JOIN "Recipes" r ON r."HouseholdId" = h."HouseholdId" AND r."Id" = h."RecipeId"
                                CROSS JOIN LATERAL (
                                    SELECT (to_tsvector('english', h.plain_title) @@ q.ts
                                            OR q.plain <% h.plain_title) AS hit
                                ) title
                                LEFT JOIN LATERAL (
                                    SELECT t.label AS found
                                    FROM unnest(r."Tags") WITH ORDINALITY AS t(label, pos)
                                    WHERE to_tsvector('english', unaccent(t.label)) @@ q.ts
                                          OR q.plain <% lower(unaccent(t.label))
                                    ORDER BY ts_rank_cd(to_tsvector('english', unaccent(t.label)), q.ts) DESC,
                                             coalesce(word_similarity(q.plain, lower(unaccent(t.label))), 0) DESC,
                                             t.pos
                                    LIMIT 1
                                ) tag ON true
                                LEFT JOIN LATERAL (
                                    SELECT l."Text" AS found
                                    FROM "RecipeIngredientGroups" g
                                    JOIN "RecipeIngredientLines" l
                                      ON l."HouseholdId" = g."HouseholdId" AND l."GroupId" = g."Id"
                                    WHERE g."HouseholdId" = r."HouseholdId" AND g."RecipeId" = r."Id"
                                      AND (to_tsvector('english', unaccent(l."Text")) @@ q.ts
                                           OR q.plain <% lower(unaccent(l."Text")))
                                    ORDER BY ts_rank_cd(to_tsvector('english', unaccent(l."Text")), q.ts) DESC,
                                             coalesce(word_similarity(q.plain, lower(unaccent(l."Text"))), 0) DESC,
                                             g."Position", l."Position"
                                    LIMIT 1
                                ) line ON true
                                LEFT JOIN LATERAL (
                                    SELECT l."Text" AS found
                                    FROM "RecipeSearch" d
                                    CROSS JOIN LATERAL unnest(d."FoodLineIds", d."FoodNames")
                                        WITH ORDINALITY AS f(line_id, names, pos)
                                    JOIN "RecipeIngredientLines" l
                                      ON l."HouseholdId" = d."HouseholdId" AND l."Id" = f.line_id
                                    WHERE d."HouseholdId" = r."HouseholdId" AND d."RecipeId" = r."Id"
                                      AND (to_tsvector('english', unaccent(f.names)) @@ q.ts
                                           OR q.plain <% f.names)
                                    ORDER BY ts_rank_cd(to_tsvector('english', unaccent(f.names)), q.ts) DESC,
                                             coalesce(word_similarity(q.plain, f.names), 0) DESC,
                                             f.pos
                                    LIMIT 1
                                ) food ON true
                                LEFT JOIN LATERAL (
                                    SELECT n.note AS found
                                    FROM unnest(r."Notes") WITH ORDINALITY AS n(note, pos)
                                    WHERE to_tsvector('english', unaccent(n.note)) @@ q.ts
                                    ORDER BY ts_rank_cd(to_tsvector('english', unaccent(n.note)), q.ts) DESC, n.pos
                                    LIMIT 1
                                ) note ON true
                                LEFT JOIN LATERAL (
                                    SELECT s."Text" AS found
                                    FROM "RecipeStepGroups" g
                                    JOIN "RecipeSteps" s
                                      ON s."HouseholdId" = g."HouseholdId" AND s."GroupId" = g."Id"
                                    WHERE g."HouseholdId" = r."HouseholdId" AND g."RecipeId" = r."Id"
                                      AND to_tsvector('english', unaccent(s."Text")) @@ q.ts
                                    ORDER BY ts_rank_cd(to_tsvector('english', unaccent(s."Text")), q.ts) DESC,
                                             g."Position", s."Position"
                                    LIMIT 1
                                ) step ON true
                                ORDER BY h.fts_rank DESC, h.fuzzy DESC, h."CreatedAt" DESC, h."Id"
                                """
                            )
                            .ToListAsync(cancellationToken);
                    },
                    cancellationToken
                )
            ).Select(hit => new RecipeListing(
                hit.Id,
                hit.Title,
                hit.CreatedAt,
                Tags: hit.Tags,
                TotalMinutes: hit.TotalMinutes,
                PrepMinutes: hit.PrepMinutes,
                CookMinutes: hit.CookMinutes,
                Match: hit.MatchKind is { } kind && hit.MatchText is { } found
                    ? new RecipeMatch(
                        Enum.Parse<RecipeMatchKind>(kind),
                        kind is nameof(RecipeMatchKind.Ingredient) or nameof(RecipeMatchKind.Tag)
                            ? found
                            : RecipeSnippet.CutSnippet(found, text)
                    )
                    : null
            )),
        ];

    public async Task<IReadOnlyList<RecipeFingerprint>> ListFingerprintsAsync(
        Guid householdId,
        int limit,
        CancellationToken cancellationToken = default
    ) =>
        await ReadFingerprintsAsync(
            householdId,
            db.Recipes.Where(r => r.HouseholdId == householdId)
                .OrderByDescending(r => r.CreatedAt)
                .ThenBy(r => r.Id)
                .Take(limit),
            cancellationToken
        );

    public async Task<IReadOnlyList<RecipeFingerprint>> ListFingerprintsByRecipeIdsAsync(
        Guid householdId,
        IReadOnlyCollection<Guid> recipeIds,
        CancellationToken cancellationToken = default
    )
    {
        if (recipeIds.Count == 0)
            return [];
        var asked = recipeIds.ToArray();
        return await ReadFingerprintsAsync(
            householdId,
            db.Recipes.Where(r => r.HouseholdId == householdId && asked.Contains(r.Id))
                .OrderBy(r => r.Id),
            cancellationToken
        );
    }

    private async Task<IReadOnlyList<RecipeFingerprint>> ReadFingerprintsAsync(
        Guid householdId,
        IQueryable<Recipe> recipes,
        CancellationToken cancellationToken
    ) =>
        [
            .. (
                await db.RunInHouseholdAsync(
                    householdId,
                    () =>
                        recipes
                            .AsNoTracking()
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

    public async Task<IReadOnlyList<RecipeLineText>> ListIngredientLinesAsync(
        Guid householdId,
        CancellationToken cancellationToken = default
    ) =>
        [
            .. (
                await db.RunInHouseholdAsync(
                    householdId,
                    () =>
                        db
                            .Database.SqlQuery<RecipeLineRow>(
                                $"""
                                SELECT g."RecipeId", l."Id" AS "LineId", l."Text", l."Food", l."SubRecipeId"
                                FROM "RecipeIngredientGroups" g
                                JOIN "RecipeIngredientLines" l
                                  ON l."HouseholdId" = g."HouseholdId" AND l."GroupId" = g."Id"
                                WHERE g."HouseholdId" = {householdId}
                                ORDER BY g."RecipeId", g."Position", l."Position"
                                """
                            )
                            .ToListAsync(cancellationToken),
                    cancellationToken
                )
            ).Select(r => new RecipeLineText(r.RecipeId, r.LineId, r.Text, r.Food, r.SubRecipeId)),
        ];

    public async Task<IReadOnlyList<RecipeLineText>> ListIngredientLinesWithLinkedAsync(
        Guid householdId,
        IReadOnlyCollection<Guid> recipeIds,
        CancellationToken cancellationToken = default
    )
    {
        if (recipeIds.Count == 0)
            return [];
        var asked = recipeIds.ToArray();
        return
        [
            .. (
                await db.RunInHouseholdAsync(
                    householdId,
                    () =>
                        db
                            .Database.SqlQuery<RecipeLineRow>(
                                $"""
                                WITH RECURSIVE reached ("RecipeId") AS (
                                    SELECT unnest({asked})
                                    UNION
                                    SELECT l."SubRecipeId"
                                    FROM reached r
                                    JOIN "RecipeIngredientGroups" g
                                      ON g."HouseholdId" = {householdId} AND g."RecipeId" = r."RecipeId"
                                    JOIN "RecipeIngredientLines" l
                                      ON l."HouseholdId" = {householdId} AND l."GroupId" = g."Id"
                                    WHERE l."SubRecipeId" IS NOT NULL
                                )
                                SELECT g."RecipeId", l."Id" AS "LineId", l."Text", l."Food", l."SubRecipeId"
                                FROM "RecipeIngredientGroups" g
                                JOIN "RecipeIngredientLines" l
                                  ON l."HouseholdId" = g."HouseholdId" AND l."GroupId" = g."Id"
                                WHERE g."HouseholdId" = {householdId}
                                  AND g."RecipeId" IN (SELECT "RecipeId" FROM reached)
                                ORDER BY g."RecipeId", g."Position", l."Position"
                                """
                            )
                            .ToListAsync(cancellationToken),
                    cancellationToken
                )
            ).Select(r => new RecipeLineText(r.RecipeId, r.LineId, r.Text, r.Food, r.SubRecipeId)),
        ];
    }

    public Task<bool> ExistsAsync(
        Guid householdId,
        Guid recipeId,
        CancellationToken cancellationToken = default
    ) =>
        db.RunInHouseholdAsync(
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
    )
    {
        var recipe = (
            await db.RunInHouseholdAsync(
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
        if (recipe is null)
            return null;

        var used = Domain.Recipes.SubRecipes.ListUsedRecipeIds(recipe);
        return used.Count == 0
            ? recipe
            : Domain.Recipes.SubRecipes.WithLinked(
                recipe,
                await ListTitlesAndYieldsAsync(householdId, used, cancellationToken)
            );
    }

    public async Task<IReadOnlyList<Domain.Recipes.Recipe>> ListByIdsAsync(
        Guid householdId,
        IReadOnlyCollection<Guid> recipeIds,
        CancellationToken cancellationToken = default
    )
    {
        if (recipeIds.Count == 0)
            return [];
        var asked = recipeIds.ToArray();
        return
        [
            .. (
                await db.RunInHouseholdAsync(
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
                            .Where(r => r.HouseholdId == householdId && asked.Contains(r.Id))
                            .ToListAsync(cancellationToken),
                    cancellationToken
                )
            ).Select(r => r.ToDomain()),
        ];
    }

    public async Task<
        IReadOnlyDictionary<Guid, Domain.Recipes.SubRecipeSummary>
    > ListTitlesAndYieldsAsync(
        Guid householdId,
        IReadOnlyCollection<Guid> recipeIds,
        CancellationToken cancellationToken = default
    )
    {
        if (recipeIds.Count == 0)
            return new Dictionary<Guid, Domain.Recipes.SubRecipeSummary>();
        var asked = recipeIds.ToArray();
        return await db.RunInHouseholdAsync<
            IReadOnlyDictionary<Guid, Domain.Recipes.SubRecipeSummary>
        >(
            householdId,
            async () =>
                (
                    await db
                        .Recipes.AsNoTracking()
                        .Where(r => r.HouseholdId == householdId && asked.Contains(r.Id))
                        .Select(r => new Recipe
                        {
                            Id = r.Id,
                            Title = r.Title,
                            YieldNumerator = r.YieldNumerator,
                            YieldDenominator = r.YieldDenominator,
                            YieldNumeratorTo = r.YieldNumeratorTo,
                            YieldDenominatorTo = r.YieldDenominatorTo,
                            YieldUnit = r.YieldUnit,
                        })
                        .ToListAsync(cancellationToken)
                ).ToDictionary(
                    r => r.Id,
                    r => new Domain.Recipes.SubRecipeSummary(r.Title, r.ToYield())
                ),
            cancellationToken
        );
    }

    public async Task<IReadOnlyList<Domain.Recipes.SubRecipeLink>> ListSubRecipeLinksAsync(
        Guid householdId,
        CancellationToken cancellationToken = default
    ) =>
        await db.RunInHouseholdAsync<IReadOnlyList<Domain.Recipes.SubRecipeLink>>(
            householdId,
            async () =>
                await (
                    from line in db.Set<IngredientLine>().AsNoTracking()
                    join owner in db.Set<IngredientGroup>().AsNoTracking()
                        on new { line.HouseholdId, Id = line.GroupId } equals new
                        {
                            owner.HouseholdId,
                            owner.Id,
                        }
                    where line.HouseholdId == householdId && line.SubRecipeId != null
                    select new Domain.Recipes.SubRecipeLink(owner.RecipeId, line.SubRecipeId!.Value)
                )
                    .Distinct()
                    .ToListAsync(cancellationToken),
            cancellationToken
        );

    public async Task AddAsync(
        Guid householdId,
        Domain.Recipes.Recipe recipe,
        Guid savedBy,
        CancellationToken cancellationToken = default
    )
    {
        var matched = recipe.MatchLines(await foods.GetAsync(cancellationToken));
        await db.RunInHouseholdTransactionAsync(
            householdId,
            async () =>
            {
                try
                {
                    db.Recipes.Add(recipe.ToRow(householdId));
                    db.RecipeVersions.Add(recipe.ToVersion(householdId, savedBy));
                    var saved = await db.SaveChangesAsync(cancellationToken);
                    await KeepSearchableAsync(householdId, recipe, matched, cancellationToken);
                    return saved;
                }
                catch
                {
                    db.ChangeTracker.Clear();
                    throw;
                }
            },
            cancellationToken
        );
    }

    public async Task<bool> ReplaceAsync(
        Guid householdId,
        Domain.Recipes.Recipe recipe,
        int expectedVersion,
        Domain.Recipes.RecipeSavedBy savedBy,
        CancellationToken cancellationToken = default
    )
    {
        var matched = recipe.MatchLines(await foods.GetAsync(cancellationToken));
        return await db.RunInHouseholdTransactionAsync(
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
                                .SetProperty(r => r.Notes, row.Notes)
                                .SetProperty(r => r.Tags, row.Tags)
                                .SetProperty(r => r.TagKeys, row.TagKeys),
                        cancellationToken
                    );
                if (claimed == 0)
                    return false;

                await ReplaceIngredientsAsync(householdId, recipe, cancellationToken);
                await ReplaceStepsAsync(householdId, recipe, cancellationToken);
                db.RecipeVersions.Add(recipe.ToVersion(householdId, savedBy));
                await db.SaveChangesAsync(cancellationToken);
                await KeepSearchableAsync(householdId, recipe, matched, cancellationToken);
                return true;
            },
            cancellationToken
        );
    }

    public async Task<bool> RemoveAsync(
        Guid householdId,
        Guid recipeId,
        CancellationToken cancellationToken = default
    ) =>
        await db.RunInHouseholdAsync(
            householdId,
            () =>
                db
                    .Recipes.Where(r => r.HouseholdId == householdId && r.Id == recipeId)
                    .ExecuteDeleteAsync(cancellationToken),
            cancellationToken
        ) > 0;

    public async Task<IReadOnlyList<RecipeSave>> ListSavesAsync(
        Guid householdId,
        Guid recipeId,
        CancellationToken cancellationToken = default
    ) =>
        await db.RunInHouseholdAsync<IReadOnlyList<RecipeSave>>(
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
            await db.RunInHouseholdAsync(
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

    /// <summary>Writes the recipe's search document and its weighted vector.</summary>
    private async Task KeepSearchableAsync(
        Guid householdId,
        Domain.Recipes.Recipe recipe,
        IReadOnlyList<LineFood> matched,
        CancellationToken cancellationToken
    )
    {
        var document = RecipeSearchDocument.From(recipe);
        await db.Database.ExecuteSqlAsync(
            $"""
            INSERT INTO "RecipeSearch" ("HouseholdId", "RecipeId", "Title", "Text", "Vector")
            VALUES (
                {householdId}, {recipe.Id},
                lower(unaccent({document.Title})),
                lower(unaccent({document.Text})),
                setweight(to_tsvector('english', unaccent({document.Title})), 'A')
                || setweight(to_tsvector('english', unaccent({document.Ingredients})), 'B')
                || setweight(to_tsvector('english', unaccent({document.Tags})), 'B')
                || setweight(to_tsvector('english', unaccent({document.Body})), 'C'))
            ON CONFLICT ("HouseholdId", "RecipeId") DO UPDATE
            SET "Title" = EXCLUDED."Title", "Text" = EXCLUDED."Text", "Vector" = EXCLUDED."Vector"
            """,
            cancellationToken
        );
        await RecipeSearchFoods.WriteAsync(db, householdId, recipe.Id, matched, cancellationToken);
    }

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
