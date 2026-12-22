using Microsoft.EntityFrameworkCore;

namespace KungFood.DataSources.Postgres.Accounts;

internal static class AccountPasswordStatements
{
    /// <summary>Sets the account's password and clears the wrong-password count and lock.</summary>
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
