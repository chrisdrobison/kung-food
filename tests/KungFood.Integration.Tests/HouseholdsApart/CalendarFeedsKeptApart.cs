using System.Text;
using KungFood.Domain.Calendar;
using KungFood.Domain.Planning;
using KungFood.Kitchen;
using KungFood.Repositories;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace KungFood.Integration.Tests.HouseholdsApart;

public class CalendarFeedsKeptApart
{
    private static readonly DateOnly Monday = new(2026, 12, 14);

    [ClassDataSource<RunningSystem>(Shared = SharedType.PerTestSession)]
    public required RunningSystem System { get; init; }

    [Test]
    public async Task A_repository_call_for_one_household_never_sees_or_changes_the_feed_of_another()
    {
        var seeded = await Databases.SeedTwoHouseholds(System);
        await using var services = await ApplicationHost.Build(System);
        await using var scope = services.CreateAsyncScope();
        var feeds = scope.ServiceProvider.GetRequiredService<ICalendarFeedRepository>();
        var hash = CalendarFeedRules.HashSecret(CalendarFeedRules.GenerateSecret())!;
        await feeds.TurnOnAsync(seeded.HouseholdA, hash, DateTimeOffset.UtcNow);

        var theirs = await feeds.FindAsync(seeded.HouseholdB);
        var replaced = await feeds.ReplaceSecretAsync(
            seeded.HouseholdB,
            CalendarFeedRules.HashSecret(CalendarFeedRules.GenerateSecret())!
        );
        var off = await feeds.TurnOffAsync(seeded.HouseholdB);

        await Assert.That(theirs).IsNull();
        await Assert.That(replaced).IsNull();
        await Assert.That(off).IsFalse();
        await Assert.That(await feeds.FindAsync(seeded.HouseholdA)).IsNotNull();
        await Assert.That(await feeds.FindHouseholdAsync(hash)).IsEqualTo(seeded.HouseholdA);
        await Assert
            .That(
                await feeds.FindHouseholdAsync(
                    CalendarFeedRules.HashSecret(CalendarFeedRules.GenerateSecret())!
                )
            )
            .IsNull();
    }

    [Test]
    public async Task Turning_on_twice_keeps_the_first_and_replacing_stops_the_old_hash_at_once()
    {
        var seeded = await Databases.SeedTwoHouseholds(System);
        await using var services = await ApplicationHost.Build(System);
        await using var scope = services.CreateAsyncScope();
        var feeds = scope.ServiceProvider.GetRequiredService<ICalendarFeedRepository>();
        var first = CalendarFeedRules.HashSecret(CalendarFeedRules.GenerateSecret())!;
        var second = CalendarFeedRules.HashSecret(CalendarFeedRules.GenerateSecret())!;
        var third = CalendarFeedRules.HashSecret(CalendarFeedRules.GenerateSecret())!;
        var turnedOn = new DateTimeOffset(2026, 12, 10, 6, 41, 21, TimeSpan.Zero);

        var on = await feeds.TurnOnAsync(seeded.HouseholdA, first, turnedOn);
        var again = await feeds.TurnOnAsync(seeded.HouseholdA, second, DateTimeOffset.UtcNow);
        var replaced = await feeds.ReplaceSecretAsync(seeded.HouseholdA, third);
        var off = await feeds.TurnOffAsync(seeded.HouseholdA);

        await Assert.That(on).IsTrue();
        await Assert.That(again).IsFalse();
        await Assert.That(replaced!.TurnedOnAt).IsEqualTo(turnedOn.ToUniversalTime());
        await Assert.That(await feeds.FindHouseholdAsync(first)).IsNull();
        await Assert.That(await feeds.FindHouseholdAsync(second)).IsNull();
        await Assert.That(off).IsTrue();
        await Assert.That(await feeds.FindHouseholdAsync(third)).IsNull();
        await Assert.That(await feeds.FindAsync(seeded.HouseholdA)).IsNull();
    }

    [Test]
    public async Task Only_the_hash_of_the_secret_is_stored()
    {
        var seeded = await Databases.SeedTwoHouseholds(System);
        await using var services = await ApplicationHost.Build(System);
        await using var scope = services.CreateAsyncScope();
        var feeds = scope.ServiceProvider.GetRequiredService<ICalendarFeedRepository>();
        var issued = CalendarFeedRules.Issue(seeded.HouseholdA, DateTimeOffset.UtcNow);
        var hash = CalendarFeedRules.HashSecret(issued.Secret)!;
        await feeds.TurnOnAsync(seeded.HouseholdA, hash, issued.Feed.TurnedOnAt);

        await using var admin = await Databases.Open(System, Databases.AdminResource);
        var stored = await Databases.QueryScalarAsync<byte[]>(
            admin,
            "SELECT \"SecretHash\" FROM \"CalendarFeeds\" WHERE \"HouseholdId\" = @household",
            ("household", seeded.HouseholdA)
        );
        var columns = await Databases.QueryScalarAsync<long>(
            admin,
            "SELECT count(*) FROM information_schema.columns WHERE table_name = 'CalendarFeeds'"
        );

        await Assert.That(stored).IsEquivalentTo(hash);
        await Assert.That(stored.Length).IsEqualTo(32);
        await Assert.That(columns).IsEqualTo(3L);
        await Assert.That(stored).IsNotEquivalentTo(Encoding.ASCII.GetBytes(issued.Secret));
    }

    [Test]
    public async Task The_meals_in_the_window_are_listed_for_the_household_alone_and_empty_weeks_are_left_out()
    {
        var seeded = await Databases.SeedTwoHouseholds(System);
        await using var services = await ApplicationHost.Build(System);
        await using var scope = services.CreateAsyncScope();
        var plans = scope.ServiceProvider.GetRequiredService<IWeekPlanRepository>();
        PlannedMeal CreateEatingOutMeal(DateOnly day, Guid eater) =>
            new(
                Guid.NewGuid(),
                day,
                0,
                PlannedMealKind.EatingOut,
                null,
                null,
                Rational.One,
                [eater],
                null
            );
        await plans.UpdateAsync(seeded.HouseholdA, Monday, plan =>
            WeekPlanRules.Add(plan, CreateEatingOutMeal(Monday, seeded.EaterA))
        );
        await plans.UpdateAsync(seeded.HouseholdA, Monday.AddDays(7 * 13), plan =>
            WeekPlanRules.Add(plan, CreateEatingOutMeal(Monday.AddDays(7 * 13), seeded.EaterA))
        );
        await plans.UpdateAsync(seeded.HouseholdB, Monday, plan =>
            WeekPlanRules.Add(plan, CreateEatingOutMeal(Monday, seeded.EaterB))
        );
        await plans.UpdateAsync(seeded.HouseholdA, Monday.AddDays(7), _ =>
            WeekPlanRules.CreateEmptyPlan(Monday.AddDays(7))
        );

        var mine = await plans.ListAsync(
            seeded.HouseholdA,
            Monday.AddDays(-28),
            Monday.AddDays(84)
        );
        var theirs = await plans.ListAsync(
            seeded.HouseholdB,
            Monday.AddDays(-28),
            Monday.AddDays(84)
        );
        var none = await plans.ListAsync(
            seeded.HouseholdA,
            Monday.AddDays(-28),
            Monday.AddDays(-7)
        );

        await Assert.That(mine.Select(p => p.Monday)).IsEquivalentTo([Monday]);
        await Assert.That(mine.Single().Meals.Single().EaterIds).IsEquivalentTo([seeded.EaterA]);
        await Assert.That(theirs.Single().Meals.Single().EaterIds).IsEquivalentTo([seeded.EaterB]);
        await Assert.That(none).IsEmpty();
    }
}
