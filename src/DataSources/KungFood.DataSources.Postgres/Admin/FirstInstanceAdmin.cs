using Microsoft.EntityFrameworkCore;

namespace KungFood.DataSources.Postgres.Admin;

internal static class FirstInstanceAdmin
{
    private const long Lock = 0x4B46_4144_4D49_4E01;

    // Takes the lock for the rest of the transaction, so a second first sign-up waits, then sees the admin the first made.
    public static async Task GrantFirstInstanceAdminAsync(
        this KungFoodDbContext db,
        Guid accountId,
        CancellationToken cancellationToken
    )
    {
        await db.LockInstanceAdminsAsync(cancellationToken);
        await db.Database.ExecuteSqlAsync(
            $"""
            INSERT INTO "InstanceAdmins" ("AccountId", "GrantedBy", "GrantedAt")
            SELECT {accountId}, NULL, now()
            WHERE NOT EXISTS (SELECT 1 FROM "InstanceAdmins")
            """,
            cancellationToken
        );
    }

    // Held until the transaction ends: whoever changes who the admins are takes turns, and counts only after the lock.
    public static Task LockInstanceAdminsAsync(
        this KungFoodDbContext db,
        CancellationToken cancellationToken
    ) => db.Database.ExecuteSqlAsync($"SELECT pg_advisory_xact_lock({Lock})", cancellationToken);
}
