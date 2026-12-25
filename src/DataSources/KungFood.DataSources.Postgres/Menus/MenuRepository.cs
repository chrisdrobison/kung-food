using KungFood.Domain.Menus;
using KungFood.Kitchen;
using KungFood.Repositories;
using Microsoft.EntityFrameworkCore;

namespace KungFood.DataSources.Postgres.Menus;

internal sealed class MenuRepository(KungFoodDbContext db) : IMenuRepository
{
    public Task<IReadOnlyList<Domain.Menus.Menu>> ListAsync(
        Guid householdId,
        CancellationToken cancellationToken = default
    ) =>
        db.RunInHouseholdAsync<IReadOnlyList<Domain.Menus.Menu>>(
            householdId,
            async () =>
            {
                var rows = await db
                    .Menus.AsNoTracking()
                    .Where(m => m.HouseholdId == householdId)
                    .OrderBy(m => m.Date)
                    .ThenBy(m => m.ServeTime)
                    .ThenBy(m => m.Id)
                    .ToListAsync(cancellationToken);
                var dishes = (
                    await db
                        .MenuDishes.AsNoTracking()
                        .Where(d => d.HouseholdId == householdId)
                        .OrderBy(d => d.Position)
                        .ToListAsync(cancellationToken)
                ).ToLookup(d => d.MenuId);
                return [.. rows.Select(m => ToMenu(m, dishes[m.Id]))];
            },
            cancellationToken
        );

    public Task<Domain.Menus.Menu?> FindAsync(
        Guid householdId,
        Guid menuId,
        CancellationToken cancellationToken = default
    ) =>
        db.RunInHouseholdAsync(
            householdId,
            () => ReadAsync(householdId, menuId, cancellationToken),
            cancellationToken
        );

    public Task<bool> AddAsync(
        Guid householdId,
        Domain.Menus.Menu menu,
        int limit,
        CancellationToken cancellationToken = default
    ) =>
        db.RunInHouseholdTransactionAsync(
            householdId,
            async () =>
            {
                var key = $"menus:{householdId}";
                await db.Database.ExecuteSqlAsync(
                    $"SELECT pg_advisory_xact_lock(hashtextextended({key}, 0))",
                    cancellationToken
                );
                if (
                    await db
                        .Menus.Where(m => m.HouseholdId == householdId)
                        .CountAsync(cancellationToken) >= limit
                )
                    return false;
                db.Menus.Add(
                    new Menu
                    {
                        HouseholdId = householdId,
                        Id = menu.Id,
                        Name = menu.Name,
                        Date = menu.Date,
                        ServeTime = menu.ServeTime,
                        People = menu.People,
                    }
                );
                db.MenuDishes.AddRange(
                    menu.Dishes.Select((d, i) => ToRow(householdId, menu.Id, d, i))
                );
                await db.SaveChangesAsync(cancellationToken);
                return true;
            },
            cancellationToken
        );

    public Task<Domain.Menus.Menu?> UpdateAsync(
        Guid householdId,
        Guid menuId,
        Func<Domain.Menus.Menu, Domain.Menus.Menu?> change,
        CancellationToken cancellationToken = default
    ) =>
        db.RunInHouseholdTransactionAsync(
            householdId,
            async () =>
            {
                var key = $"menu:{householdId}:{menuId}";
                await db.Database.ExecuteSqlAsync(
                    $"SELECT pg_advisory_xact_lock(hashtextextended({key}, 0))",
                    cancellationToken
                );
                if (await ReadAsync(householdId, menuId, cancellationToken) is not { } menu)
                    return null;
                if (change(menu) is not { } changed)
                    return null;

                await db
                    .Menus.Where(m => m.HouseholdId == householdId && m.Id == menuId)
                    .ExecuteUpdateAsync(
                        s =>
                            s.SetProperty(m => m.Name, changed.Name)
                                .SetProperty(m => m.Date, changed.Date)
                                .SetProperty(m => m.ServeTime, changed.ServeTime)
                                .SetProperty(m => m.People, changed.People),
                        cancellationToken
                    );
                await db
                    .MenuDishes.Where(d => d.HouseholdId == householdId && d.MenuId == menuId)
                    .ExecuteDeleteAsync(cancellationToken);
                DetachTrackedDishes();
                db.MenuDishes.AddRange(
                    changed.Dishes.Select((d, i) => ToRow(householdId, menuId, d, i))
                );
                await db.SaveChangesAsync(cancellationToken);
                DetachTrackedDishes();
                return changed;
            },
            cancellationToken
        );

    public Task<bool> RemoveAsync(
        Guid householdId,
        Guid menuId,
        CancellationToken cancellationToken = default
    ) =>
        db.RunInHouseholdAsync(
            householdId,
            async () =>
                await db
                    .Menus.Where(m => m.HouseholdId == householdId && m.Id == menuId)
                    .ExecuteDeleteAsync(cancellationToken) > 0,
            cancellationToken
        );

    private async Task<Domain.Menus.Menu?> ReadAsync(
        Guid householdId,
        Guid menuId,
        CancellationToken cancellationToken
    )
    {
        var row = await db
            .Menus.AsNoTracking()
            .FirstOrDefaultAsync(
                m => m.HouseholdId == householdId && m.Id == menuId,
                cancellationToken
            );
        if (row is null)
            return null;
        var dishes = await db
            .MenuDishes.AsNoTracking()
            .Where(d => d.HouseholdId == householdId && d.MenuId == menuId)
            .OrderBy(d => d.Position)
            .ToListAsync(cancellationToken);
        return ToMenu(row, dishes);
    }

    private static Domain.Menus.Menu ToMenu(Menu row, IEnumerable<MenuDish> dishes) =>
        new(
            row.Id,
            row.Name,
            row.Date,
            row.ServeTime,
            [
                .. dishes.Select(d => new Domain.Menus.MenuDish(
                    d.Id,
                    d.RecipeId,
                    d.RecipeTitle,
                    new Rational(d.ScaleNumerator, d.ScaleDenominator)
                )),
            ],
            row.People
        );

    /// <summary>Detaches tracked dishes that a bulk delete left stale.</summary>
    private void DetachTrackedDishes()
    {
        foreach (var held in db.ChangeTracker.Entries().Where(e => e.Entity is MenuDish).ToList())
            held.State = EntityState.Detached;
    }

    private static MenuDish ToRow(
        Guid householdId,
        Guid menuId,
        Domain.Menus.MenuDish dish,
        int position
    ) =>
        new()
        {
            HouseholdId = householdId,
            Id = dish.Id,
            MenuId = menuId,
            Position = position,
            RecipeId = dish.RecipeId,
            RecipeTitle = dish.Title,
            ScaleNumerator = dish.Scale.Numerator,
            ScaleDenominator = dish.Scale.Denominator,
        };
}
