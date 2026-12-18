using Microsoft.EntityFrameworkCore;

namespace KungFood.DataSources.Postgres.Accounts;

internal static class AccountPasswordStatements
{
    // Gives the account this password, replacing any it had, and clears the wrong-password count and the lock.
    public static Task<int> SetPasswordAsync(
        this KungFoodDbContext db,
        Guid accountId,
        string hash,
        DateTimeOffset setAt,
        CancellationToken cancellationToken
    ) =>
        db.Database.ExecuteSqlAsync(
            $"""
            INSERT INTO "AccountPasswords" ("AccountId", "Hash", "SetAt", "WrongAttempts", "LockedUntil")
            VALUES ({accountId}, {hash}, {setAt}, 0, NULL)
            ON CONFLICT ("AccountId") DO UPDATE
            SET "Hash" = EXCLUDED."Hash", "SetAt" = EXCLUDED."SetAt", "WrongAttempts" = 0, "LockedUntil" = NULL
            """,
            cancellationToken
        );
}
