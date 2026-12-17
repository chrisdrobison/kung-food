using KungFood.Domain.CookbookActivity;
using KungFood.Repositories;
using Microsoft.EntityFrameworkCore;

namespace KungFood.DataSources.Postgres.CookbookActivity;

internal sealed class CookbookActivityRepository(KungFoodDbContext db) : ICookbookActivityRepository
{
    private const int PerKind = 200;

    public Task<IReadOnlyList<CookbookHappening>> ListAsync(
        Guid householdId,
        Guid cookbookId,
        DateTimeOffset? since,
        CancellationToken cancellationToken = default
    ) =>
        db.InHouseholdAsync<IReadOnlyList<CookbookHappening>>(
            householdId,
            async () =>
            {
                var placed = db
                    .CookbookRecipes.AsNoTracking()
                    .Where(p => p.HouseholdId == householdId && p.CookbookId == cookbookId);

                var added = await (
                    from p in placed
                    join r in db.Recipes.AsNoTracking() on p.RecipeId equals r.Id
                    where p.AddedAt != null && (since == null || p.AddedAt >= since)
                    orderby p.AddedAt descending
                    select new
                    {
                        p.RecipeId,
                        r.Title,
                        AccountId = p.AddedBy!.Value,
                        At = p.AddedAt!.Value,
                    }
                )
                    .Take(PerKind)
                    .ToListAsync(cancellationToken);

                var changed = await (
                    from v in db.RecipeVersions.AsNoTracking()
                    join p in placed on v.RecipeId equals p.RecipeId
                    join r in db.Recipes.AsNoTracking() on v.RecipeId equals r.Id
                    where
                        v.Version > 1
                        && !v.TagsOnly
                        && (p.AddedAt == null || v.SavedAt > p.AddedAt)
                        && (since == null || v.SavedAt >= since)
                    orderby v.SavedAt descending
                    select new
                    {
                        v.RecipeId,
                        r.Title,
                        AccountId = v.SavedBy,
                        v.SavedByHouseholdId,
                        At = v.SavedAt,
                    }
                )
                    .Take(PerKind)
                    .ToListAsync(cancellationToken);

                var commented = await (
                    from c in db.RecipeComments.AsNoTracking()
                    join p in placed on c.RecipeId equals p.RecipeId
                    join r in db.Recipes.AsNoTracking() on c.RecipeId equals r.Id
                    where c.CookbookId == cookbookId && (since == null || c.WrittenAt >= since)
                    orderby c.WrittenAt descending
                    select new
                    {
                        c.RecipeId,
                        r.Title,
                        AccountId = c.WrittenBy,
                        c.WrittenByHouseholdId,
                        At = c.WrittenAt,
                        c.Text,
                    }
                )
                    .Take(PerKind)
                    .ToListAsync(cancellationToken);

                return
                [
                    .. added.Select(a => new CookbookHappening(
                        CookbookActivityKind.Added,
                        a.RecipeId,
                        a.Title,
                        a.AccountId,
                        householdId,
                        a.At,
                        null
                    )),
                    .. changed.Select(c => new CookbookHappening(
                        CookbookActivityKind.Changed,
                        c.RecipeId,
                        c.Title,
                        c.AccountId,
                        c.SavedByHouseholdId ?? householdId,
                        c.At,
                        null
                    )),
                    .. commented.Select(c => new CookbookHappening(
                        CookbookActivityKind.Commented,
                        c.RecipeId,
                        c.Title,
                        c.AccountId,
                        c.WrittenByHouseholdId,
                        c.At,
                        c.Text
                    )),
                ];
            },
            cancellationToken
        );

    public Task<IReadOnlyDictionary<Guid, DateTimeOffset>> SeenAsync(
        Guid householdId,
        Guid accountId,
        IReadOnlyCollection<Guid> cookbookIds,
        CancellationToken cancellationToken = default
    ) =>
        db.InHouseholdAsync<IReadOnlyDictionary<Guid, DateTimeOffset>>(
            householdId,
            async () =>
                await db
                    .CookbookActivityReads.AsNoTracking()
                    .Where(r =>
                        r.HouseholdId == householdId
                        && r.AccountId == accountId
                        && cookbookIds.Contains(r.CookbookId)
                    )
                    .ToDictionaryAsync(r => r.CookbookId, r => r.SeenThrough, cancellationToken),
            cancellationToken
        );

    // One statement: GREATEST keeps the later time, ON CONFLICT lets two at once take turns, and the SELECT writes nothing for a cookbook that is gone.
    public async Task MarkSeenAsync(
        Guid householdId,
        Guid accountId,
        Guid ownerHouseholdId,
        Guid cookbookId,
        DateTimeOffset through,
        CancellationToken cancellationToken = default
    ) =>
        await db.InHouseholdAsync(
            householdId,
            () =>
                db.Database.ExecuteSqlAsync(
                    $"""
                    INSERT INTO "CookbookActivityReads"
                        ("HouseholdId", "AccountId", "OwnerHouseholdId", "CookbookId", "SeenThrough")
                    SELECT {householdId}, {accountId}, c."HouseholdId", c."Id", {through}
                    FROM "Cookbooks" c
                    WHERE c."HouseholdId" = {ownerHouseholdId} AND c."Id" = {cookbookId}
                    ON CONFLICT ("HouseholdId", "AccountId", "CookbookId")
                    DO UPDATE SET "SeenThrough" = GREATEST("CookbookActivityReads"."SeenThrough", EXCLUDED."SeenThrough")
                    """,
                    cancellationToken
                ),
            cancellationToken
        );
}
