using KungFood.Domain.CookLog;
using KungFood.Kitchen;
using KungFood.Repositories;
using Microsoft.EntityFrameworkCore;

namespace KungFood.DataSources.Postgres.CookLog;

internal sealed class CookLogRepository(KungFoodDbContext db) : ICookLogRepository
{
    public Task<IReadOnlyList<Domain.CookLog.CookLogEntry>> ListAsync(
        Guid householdId,
        Guid recipeId,
        CancellationToken cancellationToken = default
    ) =>
        db.RunInHouseholdAsync(
            householdId,
            async () =>
            {
                var rows = await db
                    .CookLogEntries.AsNoTracking()
                    .Where(e => e.HouseholdId == householdId && e.RecipeId == recipeId)
                    .ToListAsync(cancellationToken);
                return await ComposeAsync(householdId, rows, cancellationToken);
            },
            cancellationToken
        );

    public Task<Domain.CookLog.CookLogEntry?> FindAsync(
        Guid householdId,
        Guid recipeId,
        Guid entryId,
        CancellationToken cancellationToken = default
    ) =>
        db.RunInHouseholdAsync(
            householdId,
            async () =>
            {
                var rows = await db
                    .CookLogEntries.AsNoTracking()
                    .Where(e =>
                        e.HouseholdId == householdId && e.RecipeId == recipeId && e.Id == entryId
                    )
                    .ToListAsync(cancellationToken);
                return (await ComposeAsync(householdId, rows, cancellationToken)).SingleOrDefault();
            },
            cancellationToken
        );

    public Task<IReadOnlyList<Domain.CookLog.CookLogEntry>> ListForPlannedMealsAsync(
        Guid householdId,
        IReadOnlyList<Guid> plannedMealIds,
        CancellationToken cancellationToken = default
    ) =>
        db.RunInHouseholdAsync(
            householdId,
            async () =>
            {
                var rows = await db
                    .CookLogEntries.AsNoTracking()
                    .Where(e =>
                        e.HouseholdId == householdId
                        && e.PlannedMealId != null
                        && plannedMealIds.Contains(e.PlannedMealId.Value)
                    )
                    .ToListAsync(cancellationToken);
                return await ComposeAsync(householdId, rows, cancellationToken);
            },
            cancellationToken
        );

    public async Task<IReadOnlyList<RecipeLastCooked>> ListLastCookedAsync(
        Guid householdId,
        CancellationToken cancellationToken = default
    ) =>
        [
            .. (
                await db.RunInHouseholdAsync(
                    householdId,
                    () =>
                        db
                            .CookLogEntries.AsNoTracking()
                            .Where(e => e.HouseholdId == householdId)
                            .GroupBy(e => e.RecipeId)
                            .Select(g => new { RecipeId = g.Key, Last = g.Max(e => e.CookedOn) })
                            .ToListAsync(cancellationToken),
                    cancellationToken
                )
            ).Select(g => new RecipeLastCooked(g.RecipeId, g.Last)),
        ];

    public async Task<IReadOnlyList<RecipeEaterVerdict>> ListRecentVerdictsAsync(
        Guid householdId,
        CancellationToken cancellationToken = default
    ) =>
        [
            .. (
                await db.RunInHouseholdAsync(
                    householdId,
                    () =>
                        (
                            from verdict in db.CookLogVerdicts.AsNoTracking()
                            join entry in db.CookLogEntries.AsNoTracking()
                                on new { verdict.HouseholdId, verdict.EntryId } equals new
                                {
                                    entry.HouseholdId,
                                    EntryId = entry.Id,
                                }
                            where entry.HouseholdId == householdId
                            select new
                            {
                                entry.RecipeId,
                                verdict.EaterId,
                                verdict.Verdict,
                                entry.CookedOn,
                                entry.RecordedAt,
                                EntryId = entry.Id,
                            }
                        ).ToListAsync(cancellationToken),
                    cancellationToken
                )
            )
                .GroupBy(v => (v.RecipeId, v.EaterId))
                .SelectMany(g =>
                    g.OrderByDescending(v => v.CookedOn)
                        .ThenByDescending(v => v.RecordedAt)
                        .ThenByDescending(v => v.EntryId)
                        .Take(2)
                )
                .Select(v => new RecipeEaterVerdict(v.RecipeId, v.EaterId, v.Verdict, v.CookedOn)),
        ];

    public Task AddAsync(
        Guid householdId,
        Domain.CookLog.CookLogEntry entry,
        CancellationToken cancellationToken = default
    ) =>
        db.RunInHouseholdAsync(
            householdId,
            async () =>
            {
                if (
                    !await db.Recipes.AnyAsync(
                        r => r.HouseholdId == householdId && r.Id == entry.RecipeId,
                        cancellationToken
                    )
                )
                    return 0;

                db.CookLogEntries.Add(RowOf(householdId, entry));
                db.CookLogVerdicts.AddRange(
                    entry.Verdicts.Select(v => RowOf(householdId, entry.Id, v))
                );
                return await db.SaveChangesAsync(cancellationToken);
            },
            cancellationToken
        );

    public async Task<bool> ReplaceAsync(
        Guid householdId,
        Domain.CookLog.CookLogEntry entry,
        CancellationToken cancellationToken = default
    ) =>
        await db.RunInHouseholdTransactionAsync(
            householdId,
            async () =>
            {
                var row = await db.CookLogEntries.FirstOrDefaultAsync(
                    e =>
                        e.HouseholdId == householdId
                        && e.RecipeId == entry.RecipeId
                        && e.Id == entry.Id,
                    cancellationToken
                );
                if (row is null)
                    return false;

                await db
                    .CookLogVerdicts.Where(v =>
                        v.HouseholdId == householdId && v.EntryId == entry.Id
                    )
                    .ExecuteDeleteAsync(cancellationToken);
                // The delete above bypasses the change tracker, which may still hold these rows from an earlier read or add.
                foreach (
                    var held in db
                        .ChangeTracker.Entries<CookLogVerdict>()
                        .Where(v => v.Entity.EntryId == entry.Id)
                        .ToList()
                )
                    held.State = EntityState.Detached;
                row.CookedOn = entry.CookedOn;
                row.ScaleNumerator = (long)entry.Scale.Numerator;
                row.ScaleDenominator = (long)entry.Scale.Denominator;
                row.Note = entry.Note;
                db.CookLogVerdicts.AddRange(
                    entry.Verdicts.Select(v => RowOf(householdId, entry.Id, v))
                );
                await db.SaveChangesAsync(cancellationToken);
                return true;
            },
            cancellationToken
        );

    public async Task<bool> RemoveAsync(
        Guid householdId,
        Guid recipeId,
        Guid entryId,
        CancellationToken cancellationToken = default
    ) =>
        await db.RunInHouseholdAsync(
            householdId,
            () =>
                db
                    .CookLogEntries.Where(e =>
                        e.HouseholdId == householdId && e.RecipeId == recipeId && e.Id == entryId
                    )
                    .ExecuteDeleteAsync(cancellationToken),
            cancellationToken
        ) > 0;

    private async Task<IReadOnlyList<Domain.CookLog.CookLogEntry>> ComposeAsync(
        Guid householdId,
        List<CookLogEntry> rows,
        CancellationToken cancellationToken
    )
    {
        var ids = rows.Select(r => r.Id).ToList();
        var verdicts = (
            await db
                .CookLogVerdicts.AsNoTracking()
                .Where(v => v.HouseholdId == householdId && ids.Contains(v.EntryId))
                .ToListAsync(cancellationToken)
        ).ToLookup(v => v.EntryId);
        return
        [
            .. rows.Select(r => new Domain.CookLog.CookLogEntry(
                r.Id,
                r.RecipeId,
                r.CookedOn,
                new Rational(r.ScaleNumerator, r.ScaleDenominator),
                r.Note,
                r.RecordedBy,
                r.RecordedAt,
                [
                    .. verdicts[r.Id]
                        .Select(v => new EaterVerdict(v.EaterId, v.EaterName, v.Verdict, v.Note)),
                ],
                r.PlannedMealId
            )),
        ];
    }

    private static CookLogEntry RowOf(Guid householdId, Domain.CookLog.CookLogEntry entry) =>
        new()
        {
            HouseholdId = householdId,
            Id = entry.Id,
            RecipeId = entry.RecipeId,
            CookedOn = entry.CookedOn,
            ScaleNumerator = (long)entry.Scale.Numerator,
            ScaleDenominator = (long)entry.Scale.Denominator,
            Note = entry.Note,
            RecordedBy = entry.RecordedBy,
            RecordedAt = entry.RecordedAt,
            PlannedMealId = entry.PlannedMealId,
        };

    private static CookLogVerdict RowOf(Guid householdId, Guid entryId, EaterVerdict verdict) =>
        new()
        {
            HouseholdId = householdId,
            EntryId = entryId,
            EaterId = verdict.EaterId,
            EaterName = verdict.EaterName,
            Verdict = verdict.Verdict,
            Note = verdict.Note,
        };
}
