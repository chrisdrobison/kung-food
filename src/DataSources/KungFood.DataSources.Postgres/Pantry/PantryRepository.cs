using KungFood.Domain.Pantry;
using KungFood.Kitchen;
using KungFood.Repositories;
using Microsoft.EntityFrameworkCore;

namespace KungFood.DataSources.Postgres.Pantry;

internal sealed class PantryRepository(KungFoodDbContext db) : IPantryRepository
{
    public Task<Domain.Pantry.HouseholdPantry> GetAsync(
        Guid householdId,
        CancellationToken cancellationToken = default
    ) =>
        db.RunInHouseholdAsync(
            householdId,
            () => ReadAsync(householdId, cancellationToken),
            cancellationToken
        );

    public Task<Domain.Pantry.HouseholdPantry?> UpdateAsync(
        Guid householdId,
        Func<Domain.Pantry.HouseholdPantry, Domain.Pantry.HouseholdPantry?> change,
        CancellationToken cancellationToken = default
    ) =>
        UpdateAsync(
            householdId,
            current =>
                change(current) is { } changed
                    ? PantryChange.Kept(changed)
                    : PantryChange.Unchanged,
            [],
            cancellationToken
        );

    public Task<string?> FindFoodByBarcodeAsync(
        Guid householdId,
        Barcode barcode,
        CancellationToken cancellationToken = default
    ) =>
        db.RunInHouseholdAsync(
            householdId,
            () =>
                db
                    .PantryBarcodes.AsNoTracking()
                    .Where(b => b.HouseholdId == householdId && b.Barcode == barcode.Digits)
                    .Select(b => b.FoodId)
                    .FirstOrDefaultAsync(cancellationToken),
            cancellationToken
        );

    public Task<Domain.Pantry.HouseholdPantry?> UpdateAsync(
        Guid householdId,
        Func<Domain.Pantry.HouseholdPantry, PantryChange> change,
        IReadOnlyList<RememberedBarcode> remember,
        CancellationToken cancellationToken = default
    ) =>
        db.RunInHouseholdTransactionAsync(
            householdId,
            async () =>
            {
                await db.Database.ExecuteSqlAsync(
                    $"""INSERT INTO "Pantries" ("HouseholdId", "CreatedAt") VALUES ({householdId}, now()) ON CONFLICT DO NOTHING""",
                    cancellationToken
                );
                await db.Database.ExecuteSqlAsync(
                    $"""SELECT "HouseholdId" FROM "Pantries" WHERE "HouseholdId" = {householdId} FOR UPDATE""",
                    cancellationToken
                );

                var made = change(await ReadAsync(householdId, cancellationToken));
                if (made.Problem is not null)
                    return null;

                foreach (var one in remember)
                    await db.Database.ExecuteSqlAsync(
                        $"""INSERT INTO "PantryBarcodes" ("HouseholdId", "Barcode", "FoodId") VALUES ({householdId}, {one.Barcode.Digits}, {one.FoodId}) ON CONFLICT ("HouseholdId", "Barcode") DO UPDATE SET "FoodId" = EXCLUDED."FoodId" """,
                        cancellationToken
                    );
                if (made.Changed is not { } changed)
                    return null;

                await db
                    .PantryLocations.Where(l => l.HouseholdId == householdId)
                    .ExecuteDeleteAsync(cancellationToken);
                DetachTrackedRows();
                for (var at = 0; at < changed.Locations.Count; at++)
                {
                    var location = changed.Locations[at];
                    db.PantryLocations.Add(
                        new PantryLocation
                        {
                            HouseholdId = householdId,
                            Id = location.Id,
                            Name = location.Name,
                            Position = at,
                        }
                    );
                    db.PantryStocks.AddRange(
                        location.Stock.Select(stock => ToRow(householdId, location.Id, stock))
                    );
                }
                await db.SaveChangesAsync(cancellationToken);
                await db
                    .Pantries.Where(p => p.HouseholdId == householdId)
                    .ExecuteUpdateAsync(
                        p => p.SetProperty(x => x.Version, x => x.Version + 1),
                        cancellationToken
                    );
                DetachTrackedRows();
                return changed with { Version = changed.Version + 1 };
            },
            cancellationToken
        );

    private async Task<Domain.Pantry.HouseholdPantry> ReadAsync(
        Guid householdId,
        CancellationToken cancellationToken
    )
    {
        // The version is read first: a change that lands between these reads then leaves a version too old, never too new.
        var version = await db
            .Pantries.AsNoTracking()
            .Where(p => p.HouseholdId == householdId)
            .Select(p => p.Version)
            .FirstOrDefaultAsync(cancellationToken);
        var locations = await db
            .PantryLocations.AsNoTracking()
            .Where(l => l.HouseholdId == householdId)
            .OrderBy(l => l.Position)
            .ToListAsync(cancellationToken);
        var stock = (
            await db
                .PantryStocks.AsNoTracking()
                .Where(s => s.HouseholdId == householdId)
                .OrderBy(s => s.Id)
                .ToListAsync(cancellationToken)
        ).ToLookup(s => s.LocationId);
        return new Domain.Pantry.HouseholdPantry(
            [
                .. locations.Select(l => new Domain.Pantry.PantryLocation(
                    l.Id,
                    l.Name,
                    [.. stock[l.Id].Select(ToDomain)]
                )),
            ],
            version
        );
    }

    /// <summary>Detaches tracked pantry rows that bulk deletes left stale.</summary>
    private void DetachTrackedRows()
    {
        foreach (
            var held in db
                .ChangeTracker.Entries()
                .Where(e => e.Entity is PantryLocation or PantryStock)
                .ToList()
        )
            held.State = EntityState.Detached;
    }

    private static PantryStock ToRow(
        Guid householdId,
        Guid locationId,
        Domain.Pantry.PantryStock stock
    ) =>
        new()
        {
            HouseholdId = householdId,
            Id = stock.Id,
            LocationId = locationId,
            FoodId = stock.FoodId,
            OwnName = stock.OwnName,
            State = stock.State,
            AmountNumerator = stock.Amount?.Lo.Numerator,
            AmountDenominator = stock.Amount?.Lo.Denominator,
            AmountUnit = stock.Amount?.Unit?.Code,
            UseBy = stock.UseBy,
        };

    private static Domain.Pantry.PantryStock ToDomain(PantryStock row) =>
        new(
            row.Id,
            row.FoodId,
            row.State,
            row is { AmountNumerator: { } numerator, AmountDenominator: { } denominator }
                ? Quantity.Exact(
                    new Rational(numerator, denominator),
                    row.AmountUnit is null ? null : Unit.Find(row.AmountUnit)
                )
                : null,
            row.UseBy,
            row.OwnName
        );
}
