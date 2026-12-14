using KungFood.Domain.Calendar;

namespace KungFood.Specs.Rules.Calendar;

public class CalendarFeedWindows
{
    [Test]
    public async Task The_window_runs_from_the_Monday_four_weeks_before_this_week_to_the_Monday_twelve_weeks_after()
    {
        var window = CalendarFeedRules.WindowOf(new DateOnly(2026, 12, 9));

        await Assert.That(window.FirstMonday).IsEqualTo(new DateOnly(2026, 11, 9));
        await Assert.That(window.LastMonday).IsEqualTo(new DateOnly(2027, 3, 1));
    }

    [Test]
    public async Task On_a_Monday_and_on_a_Sunday_the_window_is_counted_from_the_Monday_that_week_started_on()
    {
        var monday = CalendarFeedRules.WindowOf(new DateOnly(2026, 12, 7));
        var sunday = CalendarFeedRules.WindowOf(new DateOnly(2026, 12, 13));

        await Assert.That(monday).IsEqualTo(sunday);
        await Assert.That(sunday.FirstMonday).IsEqualTo(new DateOnly(2026, 11, 9));
    }

    [Test]
    public async Task The_window_lists_its_Mondays_with_both_ends_in()
    {
        var mondays = CalendarFeedRules.WindowOf(new DateOnly(2026, 12, 7)).Mondays().ToList();

        await Assert.That(mondays.Count).IsEqualTo(17);
        await Assert.That(mondays[0]).IsEqualTo(new DateOnly(2026, 11, 9));
        await Assert.That(mondays[^1]).IsEqualTo(new DateOnly(2027, 3, 1));
    }
}
