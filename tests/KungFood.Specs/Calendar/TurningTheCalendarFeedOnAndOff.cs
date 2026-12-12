using FluentResults;
using KungFood.Application.Calendar;
using KungFood.Domain.Calendar;
using KungFood.Specs.Eaters;
using KungFood.Specs.Households;
using KungFood.Testing;

namespace KungFood.Specs.Calendar;

public class TurningTheCalendarFeedOnAndOff
{
    [Test]
    public async Task A_household_starts_with_its_feed_off()
    {
        await using var system = await AccountsAndHouseholds.StartAsync();
        var sam = await SignedUpAccount.RegisterAsync(system, "sam@example.com", "Sam");

        var status = await system.Send<Result<CalendarFeed?>>(
            new GetCalendarFeedStatus(sam.Caller)
        );

        await Assert.That(status.IsSuccess).IsTrue();
        await Assert.That(status.Value).IsNull();
    }

    [Test]
    public async Task Turning_it_on_gives_a_url_safe_secret_of_at_least_256_bits_that_differs_every_time_and_the_feed_is_then_on_since_now()
    {
        await using var system = await AccountsAndHouseholds.StartAsync();
        var sam = await SignedUpAccount.RegisterAsync(system, "sam@example.com", "Sam");
        var alex = await SignedUpAccount.RegisterAsync(system, "alex@example.com", "Alex");

        var mine = await system.Send<Result<IssuedCalendarFeed>>(
            new TurnOnCalendarFeed(sam.Caller)
        );
        var theirs = await system.Send<Result<IssuedCalendarFeed>>(
            new TurnOnCalendarFeed(alex.Caller)
        );

        var status = await system.Send<Result<CalendarFeed?>>(
            new GetCalendarFeedStatus(sam.Caller)
        );
        await Assert.That(mine.IsSuccess).IsTrue();
        await Assert.That(mine.Value.Secret).IsNotEqualTo(theirs.Value.Secret);
        await Assert.That(mine.Value.Secret.Length * 6).IsGreaterThanOrEqualTo(256);
        await Assert
            .That(mine.Value.Secret.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_'))
            .IsTrue();
        await Assert.That(mine.Value.Feed.HouseholdId).IsEqualTo(sam.Caller.HouseholdId);
        await Assert
            .That(status.Value)
            .IsEqualTo(
                new CalendarFeed(sam.Caller.HouseholdId, system.Fake<FakeClock>().GetUtcNow())
            );
    }

    [Test]
    public async Task Only_the_hash_of_the_secret_is_kept()
    {
        await using var system = await AccountsAndHouseholds.StartAsync();
        var sam = await SignedUpAccount.RegisterAsync(system, "sam@example.com", "Sam");

        var turnedOn = await system.Send<Result<IssuedCalendarFeed>>(
            new TurnOnCalendarFeed(sam.Caller)
        );

        var stored = system.Fake<InMemoryCalendarFeedRepository>().StoredHashes.Single();
        await Assert.That(stored).IsEquivalentTo(CalendarFeedRules.HashOf(turnedOn.Value.Secret)!);
        await Assert.That(stored.Length).IsEqualTo(32);
    }

    [Test]
    public async Task Turning_it_on_when_it_is_on_is_refused_and_leaves_the_address_working()
    {
        await using var system = await AccountsAndHouseholds.StartAsync();
        var sam = await SignedUpAccount.RegisterAsync(system, "sam@example.com", "Sam");
        var first = await system.Send<Result<IssuedCalendarFeed>>(
            new TurnOnCalendarFeed(sam.Caller)
        );

        var again = await system.Send<Result<IssuedCalendarFeed>>(
            new TurnOnCalendarFeed(sam.Caller)
        );

        var read = await system.Send<Result<string>>(new ReadCalendarFeed(first.Value.Secret));
        await Assert.That(again.HasError<CalendarFeedAlreadyOn>()).IsTrue();
        await Assert.That(read.IsSuccess).IsTrue();
    }

    [Test]
    public async Task Making_a_new_address_stops_the_old_one_at_once_works_for_the_new_one_and_keeps_the_time_it_was_turned_on()
    {
        await using var system = await AccountsAndHouseholds.StartAsync();
        var sam = await SignedUpAccount.RegisterAsync(system, "sam@example.com", "Sam");
        var first = await system.Send<Result<IssuedCalendarFeed>>(
            new TurnOnCalendarFeed(sam.Caller)
        );
        system.Fake<FakeClock>().Advance(TimeSpan.FromDays(3));

        var replaced = await system.Send<Result<IssuedCalendarFeed>>(
            new ReplaceCalendarFeed(sam.Caller)
        );

        var old = await system.Send<Result<string>>(new ReadCalendarFeed(first.Value.Secret));
        var current = await system.Send<Result<string>>(
            new ReadCalendarFeed(replaced.Value.Secret)
        );
        await Assert.That(replaced.Value.Secret).IsNotEqualTo(first.Value.Secret);
        await Assert.That(replaced.Value.Feed.TurnedOnAt).IsEqualTo(first.Value.Feed.TurnedOnAt);
        await Assert.That(old.HasError<NoSuchCalendarFeed>()).IsTrue();
        await Assert.That(current.IsSuccess).IsTrue();
        await Assert
            .That(system.Fake<InMemoryCalendarFeedRepository>().StoredHashes.Single())
            .IsEquivalentTo(CalendarFeedRules.HashOf(replaced.Value.Secret)!);
    }

    [Test]
    public async Task Making_a_new_address_for_a_feed_that_is_off_is_refused()
    {
        await using var system = await AccountsAndHouseholds.StartAsync();
        var sam = await SignedUpAccount.RegisterAsync(system, "sam@example.com", "Sam");

        var replaced = await system.Send<Result<IssuedCalendarFeed>>(
            new ReplaceCalendarFeed(sam.Caller)
        );

        await Assert.That(replaced.HasError<CalendarFeedOff>()).IsTrue();
        await Assert.That(system.Fake<InMemoryCalendarFeedRepository>().StoredHashes).IsEmpty();
    }

    [Test]
    public async Task Turning_it_off_stops_the_address_forgets_the_hash_and_turning_it_on_again_makes_a_different_address()
    {
        await using var system = await AccountsAndHouseholds.StartAsync();
        var sam = await SignedUpAccount.RegisterAsync(system, "sam@example.com", "Sam");
        var first = await system.Send<Result<IssuedCalendarFeed>>(
            new TurnOnCalendarFeed(sam.Caller)
        );

        var off = await system.Send<Result>(new TurnOffCalendarFeed(sam.Caller));
        var offAgain = await system.Send<Result>(new TurnOffCalendarFeed(sam.Caller));

        var read = await system.Send<Result<string>>(new ReadCalendarFeed(first.Value.Secret));
        var status = await system.Send<Result<CalendarFeed?>>(
            new GetCalendarFeedStatus(sam.Caller)
        );
        var back = await system.Send<Result<IssuedCalendarFeed>>(
            new TurnOnCalendarFeed(sam.Caller)
        );
        var readOld = await system.Send<Result<string>>(new ReadCalendarFeed(first.Value.Secret));
        await Assert.That(off.IsSuccess).IsTrue();
        await Assert.That(offAgain.IsSuccess).IsTrue();
        await Assert.That(read.HasError<NoSuchCalendarFeed>()).IsTrue();
        await Assert.That(status.Value).IsNull();
        await Assert.That(back.Value.Secret).IsNotEqualTo(first.Value.Secret);
        await Assert.That(readOld.HasError<NoSuchCalendarFeed>()).IsTrue();
    }

    [Test]
    public async Task Another_household_neither_sees_turns_off_nor_replaces_our_feed()
    {
        await using var system = await AccountsAndHouseholds.StartAsync();
        var sam = await SignedUpAccount.RegisterAsync(system, "sam@example.com", "Sam");
        var alex = await SignedUpAccount.RegisterAsync(system, "alex@example.com", "Alex");
        var ours = await system.Send<Result<IssuedCalendarFeed>>(
            new TurnOnCalendarFeed(sam.Caller)
        );

        var theirStatus = await system.Send<Result<CalendarFeed?>>(
            new GetCalendarFeedStatus(alex.Caller)
        );
        var theirReplace = await system.Send<Result<IssuedCalendarFeed>>(
            new ReplaceCalendarFeed(alex.Caller)
        );
        await system.Send<Result>(new TurnOffCalendarFeed(alex.Caller));

        var read = await system.Send<Result<string>>(new ReadCalendarFeed(ours.Value.Secret));
        await Assert.That(theirStatus.Value).IsNull();
        await Assert.That(theirReplace.HasError<CalendarFeedOff>()).IsTrue();
        await Assert.That(read.IsSuccess).IsTrue();
    }

    [Test]
    [Arguments(null)]
    [Arguments("")]
    [Arguments("short")]
    [Arguments("not*url*safe*not*url*safe*not*url*safe*abc")]
    public async Task An_unknown_or_malformed_secret_is_the_same_refusal_as_a_replaced_one(
        string? secret
    )
    {
        await using var system = await AccountsAndHouseholds.StartAsync();
        var sam = await SignedUpAccount.RegisterAsync(system, "sam@example.com", "Sam");
        await system.Send<Result<IssuedCalendarFeed>>(new TurnOnCalendarFeed(sam.Caller));

        var read = await system.Send<Result<string>>(new ReadCalendarFeed(secret));
        var guess = await system.Send<Result<string>>(
            new ReadCalendarFeed(CalendarFeedRules.NewSecret())
        );

        await Assert.That(read.HasError<NoSuchCalendarFeed>()).IsTrue();
        await Assert.That(guess.HasError<NoSuchCalendarFeed>()).IsTrue();
        await Assert
            .That(read.Errors.Select(e => e.Message))
            .IsEquivalentTo(guess.Errors.Select(e => e.Message));
    }
}
