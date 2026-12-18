using KungFood.Repositories;
using Microsoft.EntityFrameworkCore;

namespace KungFood.DataSources.Postgres.Accounts;

internal sealed class PasswordResetRepository(KungFoodDbContext db) : IPasswordResetRepository
{
    public Task<bool> KeepAsync(
        Domain.Accounts.PasswordReset reset,
        byte[] tokenHash,
        DateTimeOffset since,
        int limit,
        CancellationToken cancellationToken = default
    ) =>
        db.InTransactionAsync(
            async () =>
            {
                var key = $"password-resets:{reset.AccountId}";
                await db.Database.ExecuteSqlAsync(
                    $"SELECT pg_advisory_xact_lock(hashtextextended({key}, 0))",
                    cancellationToken
                );
                var mine = db.PasswordResets.Where(r => r.AccountId == reset.AccountId);
                if (await mine.CountAsync(r => r.CreatedAt > since, cancellationToken) >= limit)
                    return false;

                await mine.Where(r => r.UsedAt == null)
                    .ExecuteUpdateAsync(
                        set => set.SetProperty(r => r.UsedAt, reset.CreatedAt),
                        cancellationToken
                    );
                await mine.Where(r => r.CreatedAt <= since).ExecuteDeleteAsync(cancellationToken);
                db.PasswordResets.Add(
                    new PasswordReset
                    {
                        Id = reset.Id,
                        AccountId = reset.AccountId,
                        TokenHash = tokenHash,
                        CreatedAt = reset.CreatedAt,
                        ExpiresAt = reset.ExpiresAt,
                    }
                );
                await db.SaveChangesAsync(cancellationToken);
                return true;
            },
            cancellationToken
        );

    // The conditional update locks the row, so a second use of the token waits, then matches nothing.
    public Task<bool> UseAsync(
        byte[] tokenHash,
        string passwordHash,
        DateTimeOffset now,
        CancellationToken cancellationToken = default
    ) =>
        db.InTransactionAsync(
            async () =>
            {
                var found = await db
                    .PasswordResets.AsNoTracking()
                    .Where(r => r.TokenHash == tokenHash)
                    .Select(r => new { r.Id, r.AccountId })
                    .FirstOrDefaultAsync(cancellationToken);
                if (found is null)
                    return false;

                var claimed = await db
                    .PasswordResets.Where(r =>
                        r.Id == found.Id && r.UsedAt == null && r.ExpiresAt > now
                    )
                    .ExecuteUpdateAsync(
                        set => set.SetProperty(r => r.UsedAt, now),
                        cancellationToken
                    );
                if (claimed == 0)
                    return false;

                await db.SetPasswordAsync(found.AccountId, passwordHash, now, cancellationToken);
                return true;
            },
            cancellationToken
        );
}
