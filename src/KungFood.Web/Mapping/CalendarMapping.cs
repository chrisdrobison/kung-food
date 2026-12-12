using KungFood.Contracts;

namespace KungFood.Web.Mapping;

internal static class CalendarMapping
{
    public static CalendarFeedStatus ToStatus(this Domain.Calendar.CalendarFeed? feed) =>
        new(feed is not null, feed?.TurnedOnAt);

    public static CalendarFeedAddress ToAddress(this Domain.Calendar.IssuedCalendarFeed issued) =>
        new(issued.Secret, $"/api/calendar/{issued.Secret}.ics", issued.Feed.TurnedOnAt);
}
