using KungFood.Domain.Planning;
using KungFood.Kitchen;
using KungFood.Repositories;
using Microsoft.Extensions.DependencyInjection;

namespace KungFood.Integration.Tests.RowLevelSecurity;

public class WeekPlansUnderRowLevelSecurity
{
    private static readonly DateOnly ThisMonday = new(2026, 12, 14);
    private static readonly DateOnly NextMonday = new(2026, 12, 21);

    [ClassDataSource<RunningSystem>(Shared = SharedType.PerTestSession)]
    public required RunningSystem System { get; init; }

    [Test]
    public async Task Meals_come_back_as_kept_and_the_next_planned_day_is_found_across_weeks()
    {
        var seeded = await Databases.SeedTwoHouseholds(System);
        await using var services = await ApplicationHost.Build(System);
        await using var scope = services.CreateAsyncScope();
        var plans = scope.ServiceProvider.GetRequiredService<IWeekPlanRepository>();
        var recipe = Guid.NewGuid();
        var eater = Guid.NewGuid();
        var tuesday = ThisMonday.AddDays(1);
        var nextThursday = NextMonday.AddDays(3);

        var kept = await plans.UpdateAsync(seeded.HouseholdA, ThisMonday, plan =>
            WeekPlanRules.Add(WeekPlanRules.Add(plan, Meal(tuesday, recipe, eater)), Out(tuesday))
        );
        await plans.UpdateAsync(seeded.HouseholdA, NextMonday, plan =>
            WeekPlanRules.Add(plan, Meal(nextThursday, recipe, eater))
        );

        await Assert.That(kept!.Meals.Count).IsEqualTo(2);
        var read = await plans.GetAsync(seeded.HouseholdA, ThisMonday);
        await Assert.That(read.Meals.Select(m => m.Position)).IsEquivalentTo(new[] { 0, 1 });
        var first = read.Meals[0];
        await Assert.That(first.Kind).IsEqualTo(PlannedMealKind.Recipe);
        await Assert.That(first.RecipeId).IsEqualTo(recipe);
        await Assert.That(first.RecipeTitle).IsEqualTo("Bread");
        await Assert.That(first.Scale).IsEqualTo(new Rational(3, 2));
        await Assert.That(first.EaterIds).IsEquivalentTo(new[] { eater });
        await Assert.That(first.Note).IsEqualTo("for guests");
        var meal = read.Meals[1];
        await Assert.That(meal.Kind).IsEqualTo(PlannedMealKind.EatingOut);
        await Assert.That(meal.RecipeId).IsNull();
        await Assert.That(meal.Scale).IsEqualTo(Rational.One);

        await Assert
            .That(await plans.NextPlannedAsync(seeded.HouseholdA, recipe, ThisMonday))
            .IsEqualTo(tuesday);
        await Assert
            .That(await plans.NextPlannedAsync(seeded.HouseholdA, recipe, tuesday.AddDays(1)))
            .IsEqualTo(nextThursday);
        await Assert
            .That(await plans.NextPlannedAsync(seeded.HouseholdA, recipe, nextThursday.AddDays(1)))
            .IsNull();
    }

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
        await using var app = await Databases.Open(System, Databases.AppResource);
        foreach (var table in new[] { "WeekPlans", "PlannedMeals" })
            await Assert
                .That(await Databases.Scalar<long>(app, $"SELECT count(*) FROM \"{table}\""))
                .IsEqualTo(0L);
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
            WeekPlanRules.Add(plan, Meal(tuesday, recipe, Guid.NewGuid()))
        );

        await Assert.That((await plans.GetAsync(seeded.HouseholdB, ThisMonday)).Meals).IsEmpty();
        await Assert
            .That(await plans.NextPlannedAsync(seeded.HouseholdB, recipe, ThisMonday))
            .IsNull();
        await plans.UpdateAsync(seeded.HouseholdB, ThisMonday, plan =>
            WeekPlanRules.Add(plan, Out(tuesday))
        );

        var a = (await plans.GetAsync(seeded.HouseholdA, ThisMonday)).Meals.Single();
        var b = (await plans.GetAsync(seeded.HouseholdB, ThisMonday)).Meals.Single();
        await Assert.That(a.Kind).IsEqualTo(PlannedMealKind.Recipe);
        await Assert.That(b.Kind).IsEqualTo(PlannedMealKind.EatingOut);

        await using var app = await Databases.Open(System, Databases.AppResource);
        foreach (var table in new[] { "WeekPlans", "PlannedMeals" })
            await Assert
                .That(await Databases.Scalar<long>(app, $"SELECT count(*) FROM \"{table}\""))
                .IsEqualTo(0L);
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
                WeekPlanRules.Add(plan, Out(ThisMonday))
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
                .That(await Databases.Scalar<long>(admin, sql, ("id", seeded.HouseholdA)))
                .IsEqualTo(0L);
            await Assert
                .That(await Databases.Scalar<long>(admin, sql, ("id", seeded.HouseholdB)))
                .IsEqualTo(1L);
        }
    }

    private static PlannedMeal Meal(DateOnly day, Guid recipe, Guid eater) =>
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

    private static PlannedMeal Out(DateOnly day) =>
        new(Guid.NewGuid(), day, 0, PlannedMealKind.EatingOut, null, null, Rational.One, [], null);
}
