using Microsoft.EntityFrameworkCore;

namespace KungFood.DataSources.Postgres.Admin;

internal static class InstanceAdminGrants
{
    private const long Lock = 0x4B46_4144_4D49_4E01;

    /// <summary>Makes the account instance admin if there is none, under the admin lock.</summary>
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

    /// <summary>Takes the instance-admin lock until the transaction ends.</summary>
    public static Task LockInstanceAdminsAsync(
        this KungFoodDbContext db,
        CancellationToken cancellationToken
    ) => db.Database.ExecuteSqlAsync($"SELECT pg_advisory_xact_lock({Lock})", cancellationToken);
}
