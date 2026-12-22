using KungFood.Domain.Households;
using KungFood.Domain.Invitations;
using KungFood.Repositories;
using Microsoft.EntityFrameworkCore;

namespace KungFood.DataSources.Postgres.Invitations;

internal sealed class InvitationRepository(KungFoodDbContext db) : IInvitationRepository
{
    public Task SaveAsync(
        Guid householdId,
        Domain.Invitations.Invitation invitation,
        byte[] tokenHash,
        CancellationToken cancellationToken = default
    ) =>
        db.RunInHouseholdAsync(
            householdId,
            async () =>
            {
                db.Invitations.Add(invitation.ToRow(tokenHash));
                return await db.SaveChangesAsync(cancellationToken);
            },
            cancellationToken
        );

    public async Task<IReadOnlyList<Domain.Invitations.Invitation>> ListOpenAsync(
        Guid householdId,
        DateTimeOffset now,
        CancellationToken cancellationToken = default
    ) =>
        [
            .. (
                await db.RunInHouseholdAsync(
                    householdId,
                    () =>
                        db
                            .Invitations.AsNoTracking()
                            .Where(i =>
                                i.HouseholdId == householdId
                                && i.UsedAt == null
                                && i.RevokedAt == null
                                && i.ExpiresAt > now
                            )
                            .OrderBy(i => i.CreatedAt)
                            .ThenBy(i => i.Id)
                            .ToListAsync(cancellationToken),
                    cancellationToken
                )
            ).Select(i => i.ToDomain()),
        ];

    public async Task<bool> RevokeAsync(
        Guid householdId,
        Guid invitationId,
        DateTimeOffset now,
        CancellationToken cancellationToken = default
    ) =>
        await db.RunInHouseholdAsync(
            householdId,
            () =>
                db
                    .Invitations.Where(i =>
                        i.HouseholdId == householdId
                        && i.Id == invitationId
                        && i.UsedAt == null
                        && i.RevokedAt == null
                        && i.ExpiresAt > now
                    )
                    .ExecuteUpdateAsync(
                        set => set.SetProperty(i => i.RevokedAt, now),
                        cancellationToken
                    ),
            cancellationToken
        ) > 0;

    /// <summary>True when the token names an invitation still open, in any household.</summary>
    public Task<bool> IsUsableAsync(
        byte[] tokenHash,
        DateTimeOffset now,
        CancellationToken cancellationToken = default
    ) =>
        db
            .Invitations.IgnoreQueryFilters()
            .AsNoTracking()
            .AnyAsync(
                i =>
                    i.TokenHash == tokenHash
                    && i.UsedAt == null
                    && i.RevokedAt == null
                    && i.ExpiresAt > now,
                cancellationToken
            );

    public async Task<InvitationAcceptance?> AcceptAsync(
        byte[] tokenHash,
        Guid accountId,
        DateTimeOffset now,
        CancellationToken cancellationToken = default
    )
    {
        var found = await db
            .Invitations.IgnoreQueryFilters()
            .AsNoTracking()
            .Where(i =>
                i.TokenHash == tokenHash
                && (
                    (i.UsedAt == null && i.RevokedAt == null && i.ExpiresAt > now)
                    || i.UsedBy == accountId
                )
            )
            .Select(i => new { i.HouseholdId, i.Id })
            .FirstOrDefaultAsync(cancellationToken);
        if (found is null)
            return null;

        // The row lock makes a second simultaneous accept wait, then match nothing.
        return await db.RunInHouseholdTransactionAsync<InvitationAcceptance?>(
            found.HouseholdId,
            async () =>
            {
                if (
                    await db.HouseholdMembers.AnyAsync(
                        m => m.HouseholdId == found.HouseholdId && m.AccountId == accountId,
                        cancellationToken
                    )
                )
                    return new InvitationAcceptance(found.HouseholdId, false);

                var used = await db
                    .Invitations.Where(i =>
                        i.HouseholdId == found.HouseholdId
                        && i.Id == found.Id
                        && i.UsedAt == null
                        && i.RevokedAt == null
                        && i.ExpiresAt > now
                    )
                    .ExecuteUpdateAsync(
                        set =>
                            set.SetProperty(i => i.UsedAt, now)
                                .SetProperty(i => i.UsedBy, accountId),
                        cancellationToken
                    );
                if (used == 0)
                    return null;

                db.HouseholdMembers.Add(
                    new Households.Member
                    {
                        HouseholdId = found.HouseholdId,
                        AccountId = accountId,
                        Role = HouseholdRole.Member,
                        JoinedAt = now,
                    }
                );
                await db.SaveChangesAsync(cancellationToken);
                return new InvitationAcceptance(found.HouseholdId, true);
            },
            cancellationToken
        );
    }
}
