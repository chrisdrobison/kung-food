using System.Text;
using KungFood.Domain.Calendar;
using KungFood.Domain.Planning;
using KungFood.Kitchen;
using KungFood.Repositories;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace KungFood.Integration.Tests.RowLevelSecurity;

public class CalendarFeedsUnderRowLevelSecurity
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
        var hash = CalendarFeedRules.HashOf(CalendarFeedRules.NewSecret())!;
        await feeds.TurnOnAsync(seeded.HouseholdA, hash, DateTimeOffset.UtcNow);

        var theirs = await feeds.GetAsync(seeded.HouseholdB);
        var replaced = await feeds.ReplaceAsync(
            seeded.HouseholdB,
            CalendarFeedRules.HashOf(CalendarFeedRules.NewSecret())!
        );
        var off = await feeds.TurnOffAsync(seeded.HouseholdB);

        await Assert.That(theirs).IsNull();
        await Assert.That(replaced).IsNull();
        await Assert.That(off).IsFalse();
        await Assert.That(await feeds.GetAsync(seeded.HouseholdA)).IsNotNull();
        await Assert.That(await feeds.FindHouseholdAsync(hash)).IsEqualTo(seeded.HouseholdA);
    }

    [Test]
    public async Task Turning_on_twice_keeps_the_first_and_replacing_stops_the_old_hash_at_once()
    {
        var seeded = await Databases.SeedTwoHouseholds(System);
        await using var services = await ApplicationHost.Build(System);
        await using var scope = services.CreateAsyncScope();
        var feeds = scope.ServiceProvider.GetRequiredService<ICalendarFeedRepository>();
        var first = CalendarFeedRules.HashOf(CalendarFeedRules.NewSecret())!;
        var second = CalendarFeedRules.HashOf(CalendarFeedRules.NewSecret())!;
        var third = CalendarFeedRules.HashOf(CalendarFeedRules.NewSecret())!;
        var turnedOn = new DateTimeOffset(2026, 12, 10, 6, 41, 21, TimeSpan.Zero);

        var on = await feeds.TurnOnAsync(seeded.HouseholdA, first, turnedOn);
        var again = await feeds.TurnOnAsync(seeded.HouseholdA, second, DateTimeOffset.UtcNow);
        var replaced = await feeds.ReplaceAsync(seeded.HouseholdA, third);
        var off = await feeds.TurnOffAsync(seeded.HouseholdA);

        await Assert.That(on).IsTrue();
        await Assert.That(again).IsFalse();
        await Assert.That(replaced!.TurnedOnAt).IsEqualTo(turnedOn.ToUniversalTime());
        await Assert.That(await feeds.FindHouseholdAsync(first)).IsNull();
        await Assert.That(await feeds.FindHouseholdAsync(second)).IsNull();
        await Assert.That(off).IsTrue();
        await Assert.That(await feeds.FindHouseholdAsync(third)).IsNull();
        await Assert.That(await feeds.GetAsync(seeded.HouseholdA)).IsNull();
    }

    [Test]
    public async Task Only_the_hash_of_the_secret_is_stored()
    {
        var seeded = await Databases.SeedTwoHouseholds(System);
        await using var services = await ApplicationHost.Build(System);
        await using var scope = services.CreateAsyncScope();
        var feeds = scope.ServiceProvider.GetRequiredService<ICalendarFeedRepository>();
        var issued = CalendarFeedRules.Issue(seeded.HouseholdA, DateTimeOffset.UtcNow);
        var hash = CalendarFeedRules.HashOf(issued.Secret)!;
        await feeds.TurnOnAsync(seeded.HouseholdA, hash, issued.Feed.TurnedOnAt);

        await using var admin = await Databases.Open(System, Databases.AdminResource);
        var stored = await Databases.Scalar<byte[]>(
            admin,
            "SELECT \"SecretHash\" FROM \"CalendarFeeds\" WHERE \"HouseholdId\" = @household",
            ("household", seeded.HouseholdA)
        );
        var columns = await Databases.Scalar<long>(
            admin,
            "SELECT count(*) FROM information_schema.columns WHERE table_name = 'CalendarFeeds'"
        );

        await Assert.That(stored).IsEquivalentTo(hash);
        await Assert.That(stored.Length).IsEqualTo(32);
        await Assert.That(columns).IsEqualTo(3L);
        await Assert.That(stored).IsNotEquivalentTo(Encoding.ASCII.GetBytes(issued.Secret));
    }

    [Test]
    [HouseholdScoping.RowLevelSecurityOnly]
    public async Task A_secret_hash_alone_lets_the_application_find_one_feed_but_change_nothing()
    {
        var seeded = await Databases.SeedTwoHouseholds(System);
        await using var services = await ApplicationHost.Build(System);
        var dataSource = services.GetRequiredService<NpgsqlDataSource>();
        var hash = CalendarFeedRules.HashOf(CalendarFeedRules.NewSecret())!;
        await using (var scope = services.CreateAsyncScope())
            await scope
                .ServiceProvider.GetRequiredService<ICalendarFeedRepository>()
                .TurnOnAsync(seeded.HouseholdA, hash, DateTimeOffset.UtcNow);

        await using var connection = await dataSource.OpenConnectionAsync();
        await using var transaction = await connection.BeginTransactionAsync();
        var unset = await Databases.Scalar<long>(
            connection,
            "SELECT count(*) FROM \"CalendarFeeds\""
        );
        await Databases.Run(
            connection,
            "SELECT set_config('kungfood.calendar_secret_hash', @hash, true)",
            (
                "hash",
                Convert.ToHexStringLower(CalendarFeedRules.HashOf(CalendarFeedRules.NewSecret())!)
            )
        );
        var wrong = await Databases.Scalar<long>(
            connection,
            "SELECT count(*) FROM \"CalendarFeeds\""
        );
        await Databases.Run(
            connection,
            "SELECT set_config('kungfood.calendar_secret_hash', @hash, true)",
            ("hash", Convert.ToHexStringLower(hash))
        );
        var right = await Databases.Scalar<long>(
            connection,
            "SELECT count(*) FROM \"CalendarFeeds\""
        );
        var plans = await Databases.Scalar<long>(
            connection,
            "SELECT count(*) FROM \"PlannedMeals\""
        );
        var updated = await Databases.Run(
            connection,
            "UPDATE \"CalendarFeeds\" SET \"SecretHash\" = '\\x00'::bytea"
        );
        var deleted = await Databases.Run(connection, "DELETE FROM \"CalendarFeeds\"");

        await Assert.That(unset).IsEqualTo(0L);
        await Assert.That(wrong).IsEqualTo(0L);
        await Assert.That(right).IsEqualTo(1L);
        await Assert.That(plans).IsEqualTo(0L);
        await Assert.That(updated).IsEqualTo(0);
        await Assert.That(deleted).IsEqualTo(0);
    }

    [Test]
    [HouseholdScoping.RowLevelSecurityOnly]
    public async Task Finding_a_household_by_hash_leaves_no_setting_behind()
    {
        var seeded = await Databases.SeedTwoHouseholds(System);
        await using var services = await ApplicationHost.Build(System);
        var dataSource = services.GetRequiredService<NpgsqlDataSource>();
        var hash = CalendarFeedRules.HashOf(CalendarFeedRules.NewSecret())!;
        await using (var scope = services.CreateAsyncScope())
        {
            var feeds = scope.ServiceProvider.GetRequiredService<ICalendarFeedRepository>();
            await feeds.TurnOnAsync(seeded.HouseholdA, hash, DateTimeOffset.UtcNow);
            await feeds.FindHouseholdAsync(hash);
        }

        await using var connection = await dataSource.OpenConnectionAsync();
        await Assert
            .That(
                await Databases.Scalar<string?>(
                    connection,
                    "SELECT nullif(current_setting('kungfood.calendar_secret_hash', true), '')"
                )
            )
            .IsNull();
        await Assert
            .That(
                await Databases.Scalar<long>(connection, "SELECT count(*) FROM \"CalendarFeeds\"")
            )
            .IsEqualTo(0L);
    }

    [Test]
    public async Task The_meals_in_the_window_are_listed_for_the_household_alone_and_empty_weeks_are_left_out()
    {
        var seeded = await Databases.SeedTwoHouseholds(System);
        await using var services = await ApplicationHost.Build(System);
        await using var scope = services.CreateAsyncScope();
        var plans = scope.ServiceProvider.GetRequiredService<IWeekPlanRepository>();
        PlannedMeal Out(DateOnly day, Guid eater) =>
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
            WeekPlanRules.Add(plan, Out(Monday, seeded.EaterA))
        );
        await plans.UpdateAsync(seeded.HouseholdA, Monday.AddDays(7 * 13), plan =>
            WeekPlanRules.Add(plan, Out(Monday.AddDays(7 * 13), seeded.EaterA))
        );
        await plans.UpdateAsync(seeded.HouseholdB, Monday, plan =>
            WeekPlanRules.Add(plan, Out(Monday, seeded.EaterB))
        );
        await plans.UpdateAsync(seeded.HouseholdA, Monday.AddDays(7), _ =>
            WeekPlanRules.Empty(Monday.AddDays(7))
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
