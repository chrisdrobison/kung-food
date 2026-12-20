using System.Globalization;
using KungFood.Domain.Accounts;
using KungFood.Domain.Admin;
using KungFood.Domain.Households;
using KungFood.Repositories;
using Microsoft.EntityFrameworkCore;

namespace KungFood.DataSources.Postgres.Admin;

internal sealed class AccountDeletionRepository(
    KungFoodDbContext db,
    IOAuthConnectionRepository connections
) : IAccountDeletionRepository
{
    // Reads memberships and household names across every household, as the admin Accounts list does (ADR 0134).
    public async Task<AccountDeletionPreview?> PreviewAsync(
        Guid accountId,
        CancellationToken cancellationToken = default
    )
    {
        if (!await db.Accounts.AnyAsync(a => a.Id == accountId, cancellationToken))
            return null;

        var names = await (
            from m in db.HouseholdMembers.IgnoreQueryFilters().AsNoTracking()
            join h in db.Households.IgnoreQueryFilters().AsNoTracking() on m.HouseholdId equals h.Id
            where
                m.AccountId == accountId
                && !db
                    .HouseholdMembers.IgnoreQueryFilters()
                    .Any(o => o.HouseholdId == m.HouseholdId && o.AccountId != accountId)
            orderby h.Name, h.Id
            select h.Name
        ).ToListAsync(cancellationToken);
        return new AccountDeletionPreview(names);
    }

    public Task<AccountDeletion> DeleteAsync(
        Guid actorId,
        Guid accountId,
        string email,
        DateTimeOffset at,
        CancellationToken cancellationToken = default
    ) =>
        db.InTransactionAsync(
            async () =>
            {
                await db.LockInstanceAdminsAsync(cancellationToken);
                var storedEmail = await EmailOfAsync(accountId, cancellationToken);
                if (storedEmail is null)
                    return Refused(AdminChange.NoSuchAccount);
                if (!AccountRules.SameEmail(email, storedEmail))
                    return Refused(AdminChange.EmailMismatch);
                if (
                    await db.InstanceAdmins.AnyAsync(
                        a => a.AccountId == accountId,
                        cancellationToken
                    )
                    && await db.Accounts.AnyAsync(
                        a => a.Id == accountId && a.DisabledAt == null,
                        cancellationToken
                    )
                    && !await db.InstanceAdmins.AnyAsync(
                        a =>
                            a.AccountId != accountId
                            && db.Accounts.Any(e => e.Id == a.AccountId && e.DisabledAt == null),
                        cancellationToken
                    )
                )
                    return Refused(AdminChange.LastAdmin);

                var actorEmail =
                    actorId == accountId
                        ? storedEmail
                        : await EmailOfAsync(actorId, cancellationToken) ?? "";
                var deleting = new List<Guid>();
                var memberships = await db
                    .HouseholdMembers.IgnoreQueryFilters()
                    .AsNoTracking()
                    .Where(m => m.AccountId == accountId)
                    .Select(m => m.HouseholdId)
                    .OrderBy(id => id)
                    .ToListAsync(cancellationToken);
                foreach (var householdId in memberships)
                    if (
                        await db.InHouseholdAsync(
                            householdId,
                            () => LeaveAsync(householdId, accountId, at, cancellationToken),
                            cancellationToken
                        )
                    )
                        deleting.Add(householdId);

                await connections.EndOfAccountAsync(accountId, cancellationToken);
                await db
                    .Accounts.Where(a => a.Id == accountId)
                    .ExecuteDeleteAsync(cancellationToken);

                db.AdminActions.Add(
                    new AdminAction
                    {
                        Id = Guid.NewGuid(),
                        AdminAccountId = actorId,
                        AdminEmail = actorEmail,
                        Action = AdminActionNames.AccountDeleted,
                        TargetKind = AdminActionNames.Account,
                        TargetId = accountId,
                        TargetName = storedEmail,
                        Details =
                            deleting.Count == 0
                                ? null
                                : string.Create(
                                    CultureInfo.InvariantCulture,
                                    $"{deleting.Count:N0} {(deleting.Count == 1 ? "household" : "households")} deleted"
                                ),
                        At = at,
                    }
                );
                await db.SaveChangesAsync(cancellationToken);
                return new AccountDeletion(AdminChange.Changed, deleting, actorEmail);
            },
            cancellationToken
        );

    // True when the household goes with the account: the account was its only member.
    private async Task<bool> LeaveAsync(
        Guid householdId,
        Guid accountId,
        DateTimeOffset at,
        CancellationToken cancellationToken
    )
    {
        await db.Database.ExecuteSqlAsync(
            $"""SELECT "AccountId" FROM "HouseholdMembers" WHERE "HouseholdId" = {householdId} ORDER BY "AccountId" FOR UPDATE""",
            cancellationToken
        );
        var others = db.HouseholdMembers.Where(m =>
            m.HouseholdId == householdId && m.AccountId != accountId
        );
        if (!await others.AnyAsync(cancellationToken))
        {
            await db
                .Households.Where(h => h.Id == householdId)
                .ExecuteUpdateAsync(
                    set =>
                        set.SetProperty(h => h.SuspendedAt, h => h.SuspendedAt ?? at)
                            .SetProperty(h => h.DeletingAt, h => h.DeletingAt ?? at),
                    cancellationToken
                );
            return true;
        }

        var wasOwner = await db.HouseholdMembers.AnyAsync(
            m =>
                m.HouseholdId == householdId
                && m.AccountId == accountId
                && m.Role == HouseholdRole.Owner,
            cancellationToken
        );
        if (
            wasOwner
            && !await others.AnyAsync(m => m.Role == HouseholdRole.Owner, cancellationToken)
        )
        {
            var successor = await others
                .OrderBy(m => m.JoinedAt != null)
                .ThenBy(m => m.JoinedAt)
                .ThenBy(m => m.Account.CreatedAt != null)
                .ThenBy(m => m.Account.CreatedAt)
                .ThenBy(m => m.AccountId)
                .Select(m => m.AccountId)
                .FirstAsync(cancellationToken);
            await db
                .HouseholdMembers.Where(m =>
                    m.HouseholdId == householdId && m.AccountId == successor
                )
                .ExecuteUpdateAsync(
                    set => set.SetProperty(m => m.Role, HouseholdRole.Owner),
                    cancellationToken
                );
        }

        return false;
    }

    private static AccountDeletion Refused(AdminChange change) => new(change, [], "");

    private Task<string?> EmailOfAsync(Guid accountId, CancellationToken cancellationToken) =>
        db
            .Accounts.AsNoTracking()
            .Where(a => a.Id == accountId)
            .Select(a => (string?)a.Email)
            .FirstOrDefaultAsync(cancellationToken);
}
