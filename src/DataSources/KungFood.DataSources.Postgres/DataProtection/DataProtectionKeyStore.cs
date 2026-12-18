using KungFood.Repositories;
using Microsoft.EntityFrameworkCore;

namespace KungFood.DataSources.Postgres.DataProtection;

internal sealed class DataProtectionKeyStore(KungFoodDbContext db, TimeProvider clock)
    : IDataProtectionKeyStore
{
    public async Task<IReadOnlyList<string>> ListAsync(
        CancellationToken cancellationToken = default
    ) =>
        await db
            .DataProtectionKeys.AsNoTracking()
            .OrderBy(k => k.CreatedAt)
            .ThenBy(k => k.Name)
            .Select(k => k.Xml)
            .ToListAsync(cancellationToken);

    public async Task KeepAsync(
        string name,
        string xml,
        CancellationToken cancellationToken = default
    ) =>
        await db.Database.ExecuteSqlAsync(
            $"""
            INSERT INTO "DataProtectionKeys" ("Name", "Xml", "CreatedAt")
            VALUES ({name}, {xml}, {clock.GetUtcNow()})
            ON CONFLICT ("Name") DO NOTHING
            """,
            cancellationToken
        );
}
