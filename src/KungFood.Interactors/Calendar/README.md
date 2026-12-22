# Calendar

The household's calendar feed of planned meals. Decision: [ADR 0060](../../../doc/decisions/0060-calendar-feed.md).

## Rules

1. `CalendarFeedRules` (Domain) makes the 256-bit URL-safe secret and its SHA-256. `ICalendarFeedRepository` stores only the hash, one row per household in `CalendarFeeds`. The lookup by hash is one of the four that ignore the household filter by name ([ADR 0065](../../../doc/decisions/0065-household-scoping-without-row-level-security.md)).
2. `ReadCalendarFeed` is the one message here with no caller. It and `FindHouseholdAsync` are in the household-scope allow list.
3. The feed covers four weeks before to twelve after the current week, by the `TimeProvider`'s UTC date, read with `IWeekPlanRepository.ListAsync` and built with `WeekPlanRules.BuildView`.
4. `CalendarFeedWriter.Write` (Domain, pure) writes the iCalendar text: escaping, 75-octet folding by Unicode scalar, CRLF.
5. `PublicCalendarFeedController` is `[AllowAnonymous]` and answers `text/calendar` with `Cache-Control: private, max-age=900` and `Referrer-Policy: no-referrer`. Every unknown address is the same 404.
6. `CalendarHandlers` turns the feed on, replaces its secret and turns it off, for any member.

## Where things are

Web app: `features/calendar/CalendarFeedSection.vue` below the week on `/plan`; `calendarFeedSource.ts` calls the four endpoints of `CalendarFeedController` and `calendarFeedAddress.ts` builds the `https` and `webcal` addresses from the page's origin.
