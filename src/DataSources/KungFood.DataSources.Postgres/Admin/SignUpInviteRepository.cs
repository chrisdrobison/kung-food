using KungFood.Domain.Admin;
using KungFood.Repositories;
using Microsoft.EntityFrameworkCore;

namespace KungFood.DataSources.Postgres.Admin;

internal sealed class SignUpInviteRepository(KungFoodDbContext db) : ISignUpInviteRepository
{
    private const string Anyone = "Anyone";

    public Task AddAsync(
        Domain.Admin.SignUpInvite invite,
        byte[] tokenHash,
        CancellationToken cancellationToken = default
    ) =>
        db.RunInTransactionAsync(
            async () =>
            {
                db.SignUpInvites.Add(
                    new SignUpInvite
                    {
                        Id = invite.Id,
                        TokenHash = tokenHash,
                        Email = invite.Email,
                        CreatedBy = invite.CreatedBy,
                        CreatedAt = invite.CreatedAt,
                        ExpiresAt = invite.ExpiresAt,
                    }
                );
                db.AdminActions.Add(
                    await BuildAdminActionAsync(
                        invite.CreatedBy,
                        AdminActionNames.SignUpInviteMade,
                        invite.Id,
                        invite.Email,
                        invite.CreatedAt,
                        cancellationToken
                    )
                );
                await db.SaveChangesAsync(cancellationToken);
                return 0;
            },
            cancellationToken
        );

    public async Task<IReadOnlyList<OpenSignUpInvite>> ListOpenAsync(
        DateTimeOffset now,
        CancellationToken cancellationToken = default
    ) =>
        [
            .. (
                await db
                    .SignUpInvites.AsNoTracking()
                    .Where(i => i.UsedAt == null && i.RevokedAt == null && i.ExpiresAt > now)
                    .OrderBy(i => i.CreatedAt)
                    .ThenBy(i => i.Id)
                    .Select(i => new
                    {
                        i.Id,
                        i.Email,
                        MadeBy = db
                            .Accounts.Where(a => a.Id == i.CreatedBy)
                            .Select(a => a.DisplayName)
                            .FirstOrDefault(),
                        i.CreatedAt,
                        i.ExpiresAt,
                    })
                    .ToListAsync(cancellationToken)
            ).Select(i => new OpenSignUpInvite(
                i.Id,
                i.Email,
                i.MadeBy ?? "",
                i.CreatedAt,
                i.ExpiresAt
            )),
        ];

    public Task<bool> RevokeAsync(
        Guid adminId,
        Guid inviteId,
        DateTimeOffset now,
        CancellationToken cancellationToken = default
    ) =>
        db.RunInTransactionAsync(
            async () =>
            {
                if (
                    await db
                        .SignUpInvites.Where(i =>
                            i.Id == inviteId
                            && i.UsedAt == null
                            && i.RevokedAt == null
                            && i.ExpiresAt > now
                        )
                        .ExecuteUpdateAsync(
                            set => set.SetProperty(i => i.RevokedAt, now),
                            cancellationToken
                        ) == 0
                )
                    return false;

                var email = await db
                    .SignUpInvites.Where(i => i.Id == inviteId)
                    .Select(i => i.Email)
                    .SingleAsync(cancellationToken);

                db.AdminActions.Add(
                    await BuildAdminActionAsync(
                        adminId,
                        AdminActionNames.SignUpInviteRevoked,
                        inviteId,
                        email,
                        now,
                        cancellationToken
                    )
                );
                await db.SaveChangesAsync(cancellationToken);
                return true;
            },
            cancellationToken
        );

    public async Task<UsableSignUpInvite?> FindUsableAsync(
        byte[] tokenHash,
        DateTimeOffset now,
        CancellationToken cancellationToken = default
    ) =>
        await db
            .SignUpInvites.AsNoTracking()
            .Where(i =>
                i.TokenHash == tokenHash
                && i.UsedAt == null
                && i.RevokedAt == null
                && i.ExpiresAt > now
            )
            .Select(i => new UsableSignUpInvite(i.Email))
            .FirstOrDefaultAsync(cancellationToken);

    private async Task<AdminAction> BuildAdminActionAsync(
        Guid adminId,
        string action,
        Guid inviteId,
        string? email,
        DateTimeOffset at,
        CancellationToken cancellationToken
    ) =>
        new()
        {
            Id = Guid.NewGuid(),
            AdminAccountId = adminId,
            AdminEmail = await db
                .Accounts.AsNoTracking()
                .Where(a => a.Id == adminId)
                .Select(a => a.Email)
                .FirstOrDefaultAsync(cancellationToken)
                ?? "",
            Action = action,
            TargetKind = AdminActionNames.SignUpInvite,
            TargetId = inviteId,
            TargetName = email ?? Anyone,
            At = at,
        };
}
