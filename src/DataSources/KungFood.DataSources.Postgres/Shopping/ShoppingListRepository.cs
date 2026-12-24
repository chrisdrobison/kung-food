using System.Numerics;
using KungFood.Domain.Shopping;
using KungFood.Kitchen;
using KungFood.Repositories;
using Microsoft.EntityFrameworkCore;

namespace KungFood.DataSources.Postgres.Shopping;

internal sealed class ShoppingListRepository(KungFoodDbContext db) : IShoppingListRepository
{
    public Task<Domain.Shopping.ShoppingList> GetAsync(
        Guid householdId,
        CancellationToken cancellationToken = default
    ) =>
        db.RunInHouseholdAsync(
            householdId,
            () => ReadAsync(householdId, cancellationToken),
            cancellationToken
        );

    public Task<Domain.Shopping.ShoppingList?> UpdateAsync(
        Guid householdId,
        Func<Domain.Shopping.ShoppingList, Domain.Shopping.ShoppingList?> change,
        CancellationToken cancellationToken = default
    ) =>
        db.RunInHouseholdTransactionAsync(
            householdId,
            async () =>
            {
                await db.Database.ExecuteSqlAsync(
                    $"""INSERT INTO "ShoppingLists" ("HouseholdId", "CreatedAt") VALUES ({householdId}, now()) ON CONFLICT DO NOTHING""",
                    cancellationToken
                );
                await db.Database.ExecuteSqlAsync(
                    $"""SELECT "HouseholdId" FROM "ShoppingLists" WHERE "HouseholdId" = {householdId} FOR UPDATE""",
                    cancellationToken
                );

                var changed = change(await ReadAsync(householdId, cancellationToken));
                if (changed is null)
                    return null;

                await db
                    .ShoppingItems.Where(i => i.HouseholdId == householdId)
                    .ExecuteDeleteAsync(cancellationToken);
                DetachTrackedRows();
                for (var at = 0; at < changed.Items.Count; at++)
                {
                    var item = changed.Items[at];
                    db.ShoppingItems.Add(ToRow(householdId, item, at));
                    db.ShoppingContributions.AddRange(
                        item.Contributions.Select(
                            (c, position) => ToRow(householdId, item.Id, c, position)
                        )
                    );
                }
                await db.SaveChangesAsync(cancellationToken);
                await db
                    .ShoppingLists.Where(l => l.HouseholdId == householdId)
                    .ExecuteUpdateAsync(
                        l => l.SetProperty(x => x.Version, x => x.Version + 1),
                        cancellationToken
                    );
                DetachTrackedRows();
                return changed with { Version = changed.Version + 1 };
            },
            cancellationToken
        );

    private async Task<Domain.Shopping.ShoppingList> ReadAsync(
        Guid householdId,
        CancellationToken cancellationToken
    )
    {
        // The version is read first: a change that lands between these reads then leaves a version too old, never too new.
        var version = await db
            .ShoppingLists.AsNoTracking()
            .Where(l => l.HouseholdId == householdId)
            .Select(l => l.Version)
            .FirstOrDefaultAsync(cancellationToken);
        var items = await db
            .ShoppingItems.AsNoTracking()
            .Where(i => i.HouseholdId == householdId)
            .OrderBy(i => i.Position)
            .ToListAsync(cancellationToken);
        var contributions = (
            await db
                .ShoppingContributions.AsNoTracking()
                .Where(c => c.HouseholdId == householdId)
                .OrderBy(c => c.Position)
                .ToListAsync(cancellationToken)
        ).ToLookup(c => c.ItemId);
        return new Domain.Shopping.ShoppingList(
            [
                .. items.Select(i => new Domain.Shopping.ShoppingItem(
                    i.Id,
                    i.FoodId,
                    i.Text,
                    i.Checked,
                    i.AddedAt,
                    [.. contributions[i.Id].Select(ToDomain)],
                    ReadQuantity(
                        i.AmountNumerator,
                        i.AmountDenominator,
                        i.AmountToNumerator,
                        i.AmountToDenominator,
                        i.AmountUnit
                    )
                )),
            ],
            version
        );
    }

    /// <summary>Detaches tracked shopping rows that bulk deletes left stale.</summary>
    private void DetachTrackedRows()
    {
        foreach (
            var held in db
                .ChangeTracker.Entries()
                .Where(e => e.Entity is ShoppingItem or ShoppingContribution)
                .ToList()
        )
            held.State = EntityState.Detached;
    }

    private static ShoppingContribution ToRow(
        Guid householdId,
        Guid itemId,
        Domain.Shopping.ShoppingContribution contribution,
        int position
    ) =>
        new()
        {
            HouseholdId = householdId,
            Id = contribution.Id,
            ItemId = itemId,
            Position = position,
            RecipeId = contribution.RecipeId,
            RecipeTitle = contribution.RecipeTitle,
            LineText = contribution.LineText,
            QuantityNumerator = contribution.Quantity?.Lo.Numerator,
            QuantityDenominator = contribution.Quantity?.Lo.Denominator,
            QuantityToNumerator = contribution.Quantity?.Hi?.Numerator,
            QuantityToDenominator = contribution.Quantity?.Hi?.Denominator,
            Unit = contribution.Quantity?.Unit?.Code,
            ScaleNumerator = contribution.Scale.Numerator,
            ScaleDenominator = contribution.Scale.Denominator,
        };

    private static ShoppingItem ToRow(
        Guid householdId,
        Domain.Shopping.ShoppingItem item,
        int position
    ) =>
        new()
        {
            HouseholdId = householdId,
            Id = item.Id,
            FoodId = item.FoodId,
            Text = item.Text,
            Checked = item.Checked,
            AddedAt = item.AddedAt,
            Position = position,
            AmountNumerator = item.ChangedAmount?.Lo.Numerator,
            AmountDenominator = item.ChangedAmount?.Lo.Denominator,
            AmountToNumerator = item.ChangedAmount?.Hi?.Numerator,
            AmountToDenominator = item.ChangedAmount?.Hi?.Denominator,
            AmountUnit = item.ChangedAmount?.Unit?.Code,
        };

    private static Domain.Shopping.ShoppingContribution ToDomain(ShoppingContribution row) =>
        new(
            row.Id,
            row.RecipeId,
            row.RecipeTitle,
            row.LineText,
            ReadQuantity(
                row.QuantityNumerator,
                row.QuantityDenominator,
                row.QuantityToNumerator,
                row.QuantityToDenominator,
                row.Unit
            ),
            new Rational(row.ScaleNumerator, row.ScaleDenominator)
        );

    private static Quantity? ReadQuantity(
        BigInteger? numerator,
        BigInteger? denominator,
        BigInteger? toNumerator,
        BigInteger? toDenominator,
        string? unitCode
    )
    {
        if (numerator is not { } top || denominator is not { } bottom)
            return null;
        var unit = unitCode is null ? null : Unit.Find(unitCode);
        return toNumerator is { } toTop && toDenominator is { } toBottom
            ? Quantity.Range(new Rational(top, bottom), new Rational(toTop, toBottom), unit)
            : Quantity.Exact(new Rational(top, bottom), unit);
    }
}
