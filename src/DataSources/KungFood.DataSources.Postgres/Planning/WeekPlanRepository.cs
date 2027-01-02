using KungFood.Domain.Planning;
using KungFood.Kitchen;
using KungFood.Repositories;
using Microsoft.EntityFrameworkCore;

namespace KungFood.DataSources.Postgres.Planning;

internal sealed class WeekPlanRepository(KungFoodDbContext db) : IWeekPlanRepository
{
    public Task<Domain.Planning.WeekPlan> GetAsync(
        Guid householdId,
        DateOnly monday,
        CancellationToken cancellationToken = default
    ) =>
        db.RunInHouseholdAsync(
            householdId,
            () => ReadAsync(householdId, monday, cancellationToken),
            cancellationToken
        );

    public Task<Domain.Planning.WeekPlan?> UpdateAsync(
        Guid householdId,
        DateOnly monday,
        Func<Domain.Planning.WeekPlan, Domain.Planning.WeekPlan?> change,
        CancellationToken cancellationToken = default
    ) =>
        db.RunInHouseholdTransactionAsync(
            householdId,
            async () =>
            {
                var key = $"week-plan:{householdId}:{monday:yyyy-MM-dd}";
                await db.Database.ExecuteSqlAsync(
                    $"SELECT pg_advisory_xact_lock(hashtextextended({key}, 0))",
                    cancellationToken
                );

                var changed = change(await ReadAsync(householdId, monday, cancellationToken));
                if (changed is null)
                    return null;

                await db.Database.ExecuteSqlAsync(
                    $"""INSERT INTO "WeekPlans" ("HouseholdId", "Monday", "CreatedAt") VALUES ({householdId}, {monday}, now()) ON CONFLICT DO NOTHING""",
                    cancellationToken
                );
                await db.Database.ExecuteSqlAsync(
                    $"""UPDATE "WeekPlans" SET "AddedToShoppingAt" = {changed.AddedToShoppingAt} WHERE "HouseholdId" = {householdId} AND "Monday" = {monday}""",
                    cancellationToken
                );
                await db
                    .PlannedMeals.Where(m => m.HouseholdId == householdId && m.Monday == monday)
                    .ExecuteDeleteAsync(cancellationToken);
                DetachTrackedMeals();
                db.PlannedMeals.AddRange(changed.Meals.Select(m => ToRow(householdId, monday, m)));
                await db.SaveChangesAsync(cancellationToken);
                DetachTrackedMeals();
                return changed;
            },
            cancellationToken
        );

    public Task<DateOnly?> FindNextPlannedDateAsync(
        Guid householdId,
        Guid recipeId,
        DateOnly from,
        CancellationToken cancellationToken = default
    ) =>
        db.RunInHouseholdAsync(
            householdId,
            () =>
                db
                    .PlannedMeals.AsNoTracking()
                    .Where(m =>
                        m.HouseholdId == householdId && m.RecipeId == recipeId && m.Day >= from
                    )
                    .MinAsync(m => (DateOnly?)m.Day, cancellationToken),
            cancellationToken
        );

    public Task<IReadOnlyList<Domain.Planning.WeekPlan>> ListAsync(
        Guid householdId,
        DateOnly firstMonday,
        DateOnly lastMonday,
        CancellationToken cancellationToken = default
    ) =>
        db.RunInHouseholdAsync<IReadOnlyList<Domain.Planning.WeekPlan>>(
            householdId,
            async () =>
                [
                    .. (
                        await db
                            .PlannedMeals.AsNoTracking()
                            .Where(m =>
                                m.HouseholdId == householdId
                                && m.Monday >= firstMonday
                                && m.Monday <= lastMonday
                            )
                            .OrderBy(m => m.Day)
                            .ThenBy(m => m.Position)
                            .ToListAsync(cancellationToken)
                    )
                        .GroupBy(m => m.Monday)
                        .OrderBy(g => g.Key)
                        .Select(g => new Domain.Planning.WeekPlan(g.Key, [.. g.Select(ToDomain)])),
                ],
            cancellationToken
        );

    private async Task<Domain.Planning.WeekPlan> ReadAsync(
        Guid householdId,
        DateOnly monday,
        CancellationToken cancellationToken
    )
    {
        var rows = await db
            .PlannedMeals.AsNoTracking()
            .Where(m => m.HouseholdId == householdId && m.Monday == monday)
            .OrderBy(m => m.Day)
            .ThenBy(m => m.Position)
            .ToListAsync(cancellationToken);
        var addedAt = await db
            .WeekPlans.AsNoTracking()
            .Where(p => p.HouseholdId == householdId && p.Monday == monday)
            .Select(p => p.AddedToShoppingAt)
            .FirstOrDefaultAsync(cancellationToken);
        return new Domain.Planning.WeekPlan(monday, [.. rows.Select(ToDomain)], addedAt);
    }

    /// <summary>Detaches tracked meals that a bulk delete left stale.</summary>
    private void DetachTrackedMeals()
    {
        foreach (
            var held in db.ChangeTracker.Entries().Where(e => e.Entity is PlannedMeal).ToList()
        )
            held.State = EntityState.Detached;
    }

    private static PlannedMeal ToRow(
        Guid householdId,
        DateOnly monday,
        Domain.Planning.PlannedMeal meal
    ) =>
        new()
        {
            HouseholdId = householdId,
            Id = meal.Id,
            Monday = monday,
            Day = meal.Day,
            Position = meal.Position,
            Kind = meal.Kind,
            RecipeId = meal.RecipeId,
            RecipeTitle = meal.RecipeTitle,
            ScaleNumerator = meal.Scale.Numerator,
            ScaleDenominator = meal.Scale.Denominator,
            EaterIds = [.. meal.EaterIds],
            Note = meal.Note,
            LeftoversOf = meal.LeftoversOf,
            CustomTitle = meal.CustomTitle,
            SkippedAt = meal.SkippedAt,
            ShoppedScaleNumerator = meal.ShoppedScale?.Numerator,
            ShoppedScaleDenominator = meal.ShoppedScale?.Denominator,
        };

    private static Domain.Planning.PlannedMeal ToDomain(PlannedMeal row) =>
        new(
            row.Id,
            row.Day,
            row.Position,
            row.Kind,
            row.RecipeId,
            row.RecipeTitle,
            new Rational(row.ScaleNumerator, row.ScaleDenominator),
            row.EaterIds,
            row.Note,
            row.LeftoversOf,
            row.SkippedAt,
            row
                is {
                    ShoppedScaleNumerator: { } numerator,
                    ShoppedScaleDenominator: { } denominator
                }
                ? new Rational(numerator, denominator)
                : null,
            row.CustomTitle
        );
}
