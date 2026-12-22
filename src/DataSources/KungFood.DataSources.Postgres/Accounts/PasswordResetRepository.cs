using KungFood.Repositories;
using Microsoft.EntityFrameworkCore;

namespace KungFood.DataSources.Postgres.Accounts;

internal sealed class PasswordResetRepository(KungFoodDbContext db) : IPasswordResetRepository
{
    public Task<bool> AddAsync(
        Domain.Accounts.PasswordReset reset,
        byte[] tokenHash,
        DateTimeOffset since,
        int limit,
        CancellationToken cancellationToken = default
    ) =>
        db.RunInTransactionAsync(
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

    /// <summary>Uses a reset token once to set the password.</summary>
    public Task<bool> ResetPasswordAsync(
        byte[] tokenHash,
        string passwordHash,
        DateTimeOffset now,
        CancellationToken cancellationToken = default
    ) =>
        db.RunInTransactionAsync(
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
