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
        await db.Database.ExecuteSqlAsync(
            $"SELECT pg_advisory_xact_lock({Lock})",
            cancellationToken
        );
        await db.Database.ExecuteSqlAsync(
            $"""
            INSERT INTO "InstanceAdmins" ("AccountId", "GrantedBy", "GrantedAt")
            SELECT {accountId}, NULL, now()
            WHERE NOT EXISTS (SELECT 1 FROM "InstanceAdmins")
            """,
            cancellationToken
        );
    }
}
