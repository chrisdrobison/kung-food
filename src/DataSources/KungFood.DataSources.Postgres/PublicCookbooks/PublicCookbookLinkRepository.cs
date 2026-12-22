using KungFood.Domain.PublicCookbooks;
using KungFood.Repositories;
using Microsoft.EntityFrameworkCore;

namespace KungFood.DataSources.Postgres.PublicCookbooks;

internal sealed class PublicCookbookLinkRepository(KungFoodDbContext db)
    : IPublicCookbookLinkRepository
{
    public Task<Domain.PublicCookbooks.PublicCookbookLink?> FindAsync(
        Guid householdId,
        Guid cookbookId,
        CancellationToken cancellationToken = default
    ) =>
        db.RunInHouseholdAsync(
            householdId,
            () => ReadAsync(householdId, cookbookId, cancellationToken),
            cancellationToken
        );

    public Task<Domain.PublicCookbooks.PublicCookbookLink> TurnOnAsync(
        Guid householdId,
        Guid cookbookId,
        Guid createdBy,
        string token,
        DateTimeOffset now,
        CancellationToken cancellationToken = default
    ) =>
        db.RunInHouseholdAsync(
            householdId,
            async () =>
            {
                // Two members turning it on at once both insert; the key lets one row in and both read it.
                await db.Database.ExecuteSqlAsync(
                    $"""INSERT INTO "PublicCookbookLinks" ("HouseholdId", "CookbookId", "Token", "CreatedBy", "CreatedAt") VALUES ({householdId}, {cookbookId}, {token}, {createdBy}, {now}) ON CONFLICT ("HouseholdId", "CookbookId") DO NOTHING""",
                    cancellationToken
                );
                return (await ReadAsync(householdId, cookbookId, cancellationToken))!;
            },
            cancellationToken
        );

    public async Task<bool> TurnOffAsync(
        Guid householdId,
        Guid cookbookId,
        CancellationToken cancellationToken = default
    ) =>
        await db.RunInHouseholdAsync(
            householdId,
            () =>
                db
                    .PublicCookbookLinks.Where(l =>
                        l.HouseholdId == householdId && l.CookbookId == cookbookId
                    )
                    .ExecuteDeleteAsync(cancellationToken),
            cancellationToken
        ) > 0;

    public Task<PublicCookbookAccess?> FindByTokenAsync(
        string token,
        CancellationToken cancellationToken = default
    ) =>
        db
            .PublicCookbookLinks.IgnoreQueryFilters()
            .AsNoTracking()
            .Where(l =>
                l.Token == token
                && !db
                    .Households.IgnoreQueryFilters()
                    .Any(h => h.Id == l.HouseholdId && h.SuspendedAt != null)
            )
            .Select(l => new PublicCookbookAccess(l.HouseholdId, l.CookbookId))
            .FirstOrDefaultAsync(cancellationToken);

    private async Task<Domain.PublicCookbooks.PublicCookbookLink?> ReadAsync(
        Guid householdId,
        Guid cookbookId,
        CancellationToken cancellationToken
    ) =>
        await db
            .PublicCookbookLinks.AsNoTracking()
            .Where(l => l.HouseholdId == householdId && l.CookbookId == cookbookId)
            .Select(l => new Domain.PublicCookbooks.PublicCookbookLink(
                l.CookbookId,
                l.Token,
                l.CreatedAt
            ))
            .FirstOrDefaultAsync(cancellationToken);
}
