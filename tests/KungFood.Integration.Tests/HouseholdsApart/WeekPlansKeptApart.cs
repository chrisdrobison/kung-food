using KungFood.Domain.Planning;
using KungFood.Kitchen;
using KungFood.Repositories;
using Microsoft.Extensions.DependencyInjection;

namespace KungFood.Integration.Tests.HouseholdsApart;

public class WeekPlansKeptApart
{
    private static readonly DateOnly ThisMonday = new(2026, 12, 14);

    [ClassDataSource<RunningSystem>(Shared = SharedType.PerTestSession)]
    public required RunningSystem System { get; init; }

    [Test]
    public async Task Reading_an_unplanned_week_or_changing_nothing_makes_no_row()
    {
        var seeded = await Databases.SeedTwoHouseholds(System);
        await using var services = await ApplicationHost.Build(System);
        await using var scope = services.CreateAsyncScope();
        var plans = scope.ServiceProvider.GetRequiredService<IWeekPlanRepository>();

        var empty = await plans.GetAsync(seeded.HouseholdA, ThisMonday);
        var unchanged = await plans.UpdateAsync(seeded.HouseholdA, ThisMonday, _ => null);

        await Assert.That(empty.Meals).IsEmpty();
        await Assert.That(unchanged).IsNull();
    }

    [Test]
    public async Task Another_household_sees_none_of_it_and_has_its_own_plan_of_the_same_week()
    {
        var seeded = await Databases.SeedTwoHouseholds(System);
        await using var services = await ApplicationHost.Build(System);
        await using var scope = services.CreateAsyncScope();
        var plans = scope.ServiceProvider.GetRequiredService<IWeekPlanRepository>();
        var recipe = Guid.NewGuid();
        var tuesday = ThisMonday.AddDays(1);
        await plans.UpdateAsync(seeded.HouseholdA, ThisMonday, plan =>
            WeekPlanRules.Add(plan, CreatePlannedMeal(tuesday, recipe, Guid.NewGuid()))
        );

        await Assert.That((await plans.GetAsync(seeded.HouseholdB, ThisMonday)).Meals).IsEmpty();
        await Assert
            .That(await plans.FindNextPlannedDateAsync(seeded.HouseholdB, recipe, ThisMonday))
            .IsNull();
        await plans.UpdateAsync(seeded.HouseholdB, ThisMonday, plan =>
            WeekPlanRules.Add(plan, CreateEatingOutMeal(tuesday))
        );

        var a = (await plans.GetAsync(seeded.HouseholdA, ThisMonday)).Meals.Single();
        var b = (await plans.GetAsync(seeded.HouseholdB, ThisMonday)).Meals.Single();
        await Assert.That(a.Kind).IsEqualTo(PlannedMealKind.Recipe);
        await Assert.That(b.Kind).IsEqualTo(PlannedMealKind.EatingOut);
    }

    [Test]
    public async Task Removing_a_household_removes_its_plans_and_meals_and_not_the_others()
    {
        var seeded = await Databases.SeedTwoHouseholds(System);
        await using var services = await ApplicationHost.Build(System);
        await using var scope = services.CreateAsyncScope();
        var plans = scope.ServiceProvider.GetRequiredService<IWeekPlanRepository>();
        foreach (var household in new[] { seeded.HouseholdA, seeded.HouseholdB })
            await plans.UpdateAsync(household, ThisMonday, plan =>
                WeekPlanRules.Add(plan, CreateEatingOutMeal(ThisMonday))
            );

        await using var admin = await Databases.Open(System, Databases.AdminResource);
        await Databases.Run(
            admin,
            "DELETE FROM \"Households\" WHERE \"Id\" = @id",
            ("id", seeded.HouseholdA)
        );

        foreach (var table in new[] { "WeekPlans", "PlannedMeals" })
        {
            var sql = $"SELECT count(*) FROM \"{table}\" WHERE \"HouseholdId\" = @id";
            await Assert
                .That(await Databases.QueryScalarAsync<long>(admin, sql, ("id", seeded.HouseholdA)))
                .IsEqualTo(0L);
            await Assert
                .That(await Databases.QueryScalarAsync<long>(admin, sql, ("id", seeded.HouseholdB)))
                .IsEqualTo(1L);
        }
    }

    private static PlannedMeal CreatePlannedMeal(DateOnly day, Guid recipe, Guid eater) =>
        new(
            Guid.NewGuid(),
            day,
            0,
            PlannedMealKind.Recipe,
            recipe,
            "Bread",
            new Rational(3, 2),
            [eater],
            "for guests"
        );

    private static PlannedMeal CreateEatingOutMeal(DateOnly day) =>
        new(Guid.NewGuid(), day, 0, PlannedMealKind.EatingOut, null, null, Rational.One, [], null);
}
