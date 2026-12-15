using KungFood.Repositories;
using Microsoft.EntityFrameworkCore;

namespace KungFood.DataSources.Postgres.OAuth;

internal sealed class OAuthKeyStore(KungFoodDbContext db, TimeProvider clock) : IOAuthKeyStore
{
    public Task<byte[]?> FindAsync(CancellationToken cancellationToken = default) =>
        db
            .OAuthSigningKeys.AsNoTracking()
            .Where(k => k.Id == OAuthSigningKey.TheOne)
            .Select(k => (byte[]?)k.Sealed)
            .FirstOrDefaultAsync(cancellationToken);

    public async Task<byte[]> KeepAsync(
        byte[] sealedKey,
        CancellationToken cancellationToken = default
    )
    {
        await db.Database.ExecuteSqlAsync(
            $"""
            INSERT INTO "OAuthSigningKeys" ("Id", "Sealed", "CreatedAt")
            VALUES ({OAuthSigningKey.TheOne}, {sealedKey}, {clock.GetUtcNow()})
            ON CONFLICT ("Id") DO NOTHING
            """,
            cancellationToken
        );
        return (await FindAsync(cancellationToken))!;
    }
}
