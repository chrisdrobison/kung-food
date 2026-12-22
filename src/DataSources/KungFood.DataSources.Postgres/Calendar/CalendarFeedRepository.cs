using KungFood.Repositories;
using Microsoft.EntityFrameworkCore;

namespace KungFood.DataSources.Postgres.Calendar;

internal sealed class CalendarFeedRepository(KungFoodDbContext db) : ICalendarFeedRepository
{
    public Task<Domain.Calendar.CalendarFeed?> FindAsync(
        Guid householdId,
        CancellationToken cancellationToken = default
    ) =>
        db.RunInHouseholdAsync(
            householdId,
            () => ReadAsync(householdId, cancellationToken),
            cancellationToken
        );

    public async Task<bool> TurnOnAsync(
        Guid householdId,
        byte[] secretHash,
        DateTimeOffset now,
        CancellationToken cancellationToken = default
    ) =>
        await db.RunInHouseholdAsync(
            householdId,
            () =>
                db.Database.ExecuteSqlAsync(
                    $"""INSERT INTO "CalendarFeeds" ("HouseholdId", "SecretHash", "TurnedOnAt") VALUES ({householdId}, {secretHash}, {now}) ON CONFLICT DO NOTHING""",
                    cancellationToken
                ),
            cancellationToken
        ) > 0;

    public Task<Domain.Calendar.CalendarFeed?> ReplaceSecretAsync(
        Guid householdId,
        byte[] secretHash,
        CancellationToken cancellationToken = default
    ) =>
        db.RunInHouseholdAsync(
            householdId,
            async () =>
                await db
                    .CalendarFeeds.Where(f => f.HouseholdId == householdId)
                    .ExecuteUpdateAsync(
                        set => set.SetProperty(f => f.SecretHash, secretHash),
                        cancellationToken
                    ) > 0
                    ? await ReadAsync(householdId, cancellationToken)
                    : null,
            cancellationToken
        );

    public async Task<bool> TurnOffAsync(
        Guid householdId,
        CancellationToken cancellationToken = default
    ) =>
        await db.RunInHouseholdAsync(
            householdId,
            () =>
                db
                    .CalendarFeeds.Where(f => f.HouseholdId == householdId)
                    .ExecuteDeleteAsync(cancellationToken),
            cancellationToken
        ) > 0;

    public Task<Guid?> FindHouseholdAsync(
        byte[] secretHash,
        CancellationToken cancellationToken = default
    ) =>
        db
            .CalendarFeeds.IgnoreQueryFilters()
            .AsNoTracking()
            .Where(f =>
                f.SecretHash == secretHash
                && !db
                    .Households.IgnoreQueryFilters()
                    .Any(h => h.Id == f.HouseholdId && h.SuspendedAt != null)
            )
            .Select(f => (Guid?)f.HouseholdId)
            .FirstOrDefaultAsync(cancellationToken);

    private async Task<Domain.Calendar.CalendarFeed?> ReadAsync(
        Guid householdId,
        CancellationToken cancellationToken
    ) =>
        await db
            .CalendarFeeds.AsNoTracking()
            .Where(f => f.HouseholdId == householdId)
            .Select(f => new Domain.Calendar.CalendarFeed(f.HouseholdId, f.TurnedOnAt))
            .FirstOrDefaultAsync(cancellationToken);
}
