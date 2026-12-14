using FluentResults;
using KungFood.Application.Calendar;
using KungFood.Domain.Calendar;
using KungFood.Integration.Tests.UseCases;
using static KungFood.Integration.Tests.Calendar.CalendarScenes;

namespace KungFood.Integration.Tests.Calendar;

// Only the hash is stored (HouseholdsApart/CalendarFeedsKeptApart); the secret and window rules are in Specs/Rules/Calendar.
public class TurningTheCalendarFeedOnAndOff
{
    [ClassDataSource<UseCaseSystem>(Shared = SharedType.PerTestSession)]
    public required UseCaseSystem App { get; init; }

    [Test]
    public async Task A_household_starts_with_its_feed_off()
    {
        var sam = await App.NewHouseholdAsync();

        var status = await App.Send<Result<CalendarFeed?>>(new GetCalendarFeedStatus(sam));

        await Assert.That(status.IsSuccess).IsTrue();
        await Assert.That(status.Value).IsNull();
    }

    [Test]
    public async Task Turning_it_on_makes_an_address_that_reads_and_the_feed_is_then_on_since_now()
    {
        var (sam, alex) = await App.TwoHouseholdsAsync();

        var mine = await App.Send<Result<IssuedCalendarFeed>>(new TurnOnCalendarFeed(sam));
        var theirs = await App.Send<Result<IssuedCalendarFeed>>(new TurnOnCalendarFeed(alex));

        var status = await App.Send<Result<CalendarFeed?>>(new GetCalendarFeedStatus(sam));
        var read = await App.ReadFeed(mine.Value.Secret);
        await Assert.That(mine.IsSuccess).IsTrue();
        await Assert.That(mine.Value.Secret).IsNotEqualTo(theirs.Value.Secret);
        await Assert.That(mine.Value.Feed.HouseholdId).IsEqualTo(sam.HouseholdId);
        await Assert
            .That(status.Value)
            .IsEqualTo(new CalendarFeed(sam.HouseholdId, App.Clock.GetUtcNow()));
        await Assert.That(read.IsSuccess).IsTrue();
    }

    [Test]
    public async Task Turning_it_on_when_it_is_on_is_refused_and_leaves_the_address_working()
    {
        var sam = await App.NewHouseholdAsync();
        var first = await App.TurnOn(sam);

        var again = await App.Send<Result<IssuedCalendarFeed>>(new TurnOnCalendarFeed(sam));

        var read = await App.ReadFeed(first);
        await Assert.That(again.HasError<CalendarFeedAlreadyOn>()).IsTrue();
        await Assert.That(read.IsSuccess).IsTrue();
    }

    [Test]
    public async Task Making_a_new_address_stops_the_old_one_at_once_works_for_the_new_one_and_keeps_the_time_it_was_turned_on()
    {
        var sam = await App.NewHouseholdAsync();
        var first = await App.Send<Result<IssuedCalendarFeed>>(new TurnOnCalendarFeed(sam));
        App.Clock.Advance(TimeSpan.FromDays(3));

        var replaced = await App.Send<Result<IssuedCalendarFeed>>(new ReplaceCalendarFeed(sam));

        var old = await App.ReadFeed(first.Value.Secret);
        var current = await App.ReadFeed(replaced.Value.Secret);
        var status = await App.Send<Result<CalendarFeed?>>(new GetCalendarFeedStatus(sam));
        await Assert.That(replaced.Value.Secret).IsNotEqualTo(first.Value.Secret);
        await Assert.That(replaced.Value.Feed.TurnedOnAt).IsEqualTo(first.Value.Feed.TurnedOnAt);
        await Assert.That(status.Value!.TurnedOnAt).IsEqualTo(first.Value.Feed.TurnedOnAt);
        await Assert.That(old.HasError<NoSuchCalendarFeed>()).IsTrue();
        await Assert.That(current.IsSuccess).IsTrue();
    }

    [Test]
    public async Task Making_a_new_address_for_a_feed_that_is_off_is_refused_and_leaves_it_off()
    {
        var sam = await App.NewHouseholdAsync();

        var replaced = await App.Send<Result<IssuedCalendarFeed>>(new ReplaceCalendarFeed(sam));

        var status = await App.Send<Result<CalendarFeed?>>(new GetCalendarFeedStatus(sam));
        await Assert.That(replaced.HasError<CalendarFeedOff>()).IsTrue();
        await Assert.That(status.Value).IsNull();
    }

    [Test]
    public async Task Turning_it_off_stops_the_address_and_turning_it_on_again_makes_a_different_address()
    {
        var sam = await App.NewHouseholdAsync();
        var first = await App.TurnOn(sam);

        var off = await App.Send<Result>(new TurnOffCalendarFeed(sam));
        var offAgain = await App.Send<Result>(new TurnOffCalendarFeed(sam));

        var read = await App.ReadFeed(first);
        var status = await App.Send<Result<CalendarFeed?>>(new GetCalendarFeedStatus(sam));
        var back = await App.Send<Result<IssuedCalendarFeed>>(new TurnOnCalendarFeed(sam));
        var readOld = await App.ReadFeed(first);
        var readNew = await App.ReadFeed(back.Value.Secret);
        await Assert.That(off.IsSuccess).IsTrue();
        await Assert.That(offAgain.IsSuccess).IsTrue();
        await Assert.That(read.HasError<NoSuchCalendarFeed>()).IsTrue();
        await Assert.That(status.Value).IsNull();
        await Assert.That(back.Value.Secret).IsNotEqualTo(first);
        await Assert.That(readOld.HasError<NoSuchCalendarFeed>()).IsTrue();
        await Assert.That(readNew.IsSuccess).IsTrue();
    }

    [Test]
    public async Task Another_household_neither_sees_turns_off_nor_replaces_our_feed()
    {
        var (sam, alex) = await App.TwoHouseholdsAsync();
        var ours = await App.TurnOn(sam);

        var theirStatus = await App.Send<Result<CalendarFeed?>>(new GetCalendarFeedStatus(alex));
        var theirReplace = await App.Send<Result<IssuedCalendarFeed>>(
            new ReplaceCalendarFeed(alex)
        );
        await App.Send<Result>(new TurnOffCalendarFeed(alex));

        var read = await App.ReadFeed(ours);
        await Assert.That(theirStatus.Value).IsNull();
        await Assert.That(theirReplace.HasError<CalendarFeedOff>()).IsTrue();
        await Assert.That(read.IsSuccess).IsTrue();
    }

    [Test]
    [Arguments(null)]
    [Arguments("short")]
    [Arguments("not*url*safe*not*url*safe*not*url*safe*abcd")]
    public async Task An_unknown_or_malformed_secret_is_the_same_refusal_as_a_replaced_one(
        string? secret
    )
    {
        var sam = await App.NewHouseholdAsync();
        var first = await App.TurnOn(sam);
        await App.Send<Result<IssuedCalendarFeed>>(new ReplaceCalendarFeed(sam));

        var read = await App.ReadFeed(secret);
        var guess = await App.ReadFeed(CalendarFeedRules.NewSecret());
        var replaced = await App.ReadFeed(first);

        await Assert.That(read.HasError<NoSuchCalendarFeed>()).IsTrue();
        await Assert.That(guess.HasError<NoSuchCalendarFeed>()).IsTrue();
        await Assert
            .That(read.Errors.Select(e => e.Message))
            .IsEquivalentTo(replaced.Errors.Select(e => e.Message));
        await Assert
            .That(guess.Errors.Select(e => e.Message))
            .IsEquivalentTo(replaced.Errors.Select(e => e.Message));
    }
}
