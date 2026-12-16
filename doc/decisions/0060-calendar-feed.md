# 0060: Calendar feed

Date: 2026-12-12. Status: accepted.

## Context

Issue 225, Phase 2 item 5 of the [roadmap](../plans/08-roadmap.md). The week plan ([ADR 0051](0051-week-plan-by-hand.md)) lives in the app; a household also wants to see it in the calendar app on its phones and on a wall display. Calendar apps read a feed from an address: they cannot sign in with a passkey or a cookie, so the address itself must be the credential. Out of scope: a feed per member, times of day, alarms, writing back from a calendar, and any model call.

## Decision

1. **One feed per household, off until a member turns it on.** Any member may turn it on, replace its address or turn it off. `CalendarFeeds` has one row per household: the household id, the SHA-256 of the secret and when the feed was first turned on. Off is no row.
2. **The secret is the address.** Turning on makes 32 random bytes from the system generator, written as 43 URL-safe characters (256 bits), and the answer carries it once, with the path `/api/calendar/{secret}.ics`. Only its hash is stored, as for invitation tokens ([ADR 0014](0014-invitations.md)); no later read gives it back. The web app builds the full address from the origin it was served from.
3. **Replacing and turning off.** "Make a new address" swaps the hash in one update, so the old address finds nothing at once, and keeps the time the feed was first turned on. "Turn off" deletes the row. Turning on a feed that is on is `calendar-feed-already-on` (409) and replacing a feed that is off is `calendar-feed-off` (409), so a second device cannot silently replace the address the first one just showed. Turning off a feed that is off is a 204.
4. **The anonymous read.** `GET /api/calendar/{secret}.ics` is `[AllowAnonymous]` and answers `text/calendar; charset=utf-8` with `Cache-Control: private, max-age=900` and `Referrer-Policy: no-referrer`. An unknown, replaced or turned-off secret, and text not shaped like a secret, are one 404 problem with one body (its `instance` is fixed so the secret is not echoed), and carry `Cache-Control: no-store`. The lookup is by hash only.
5. **Row-level security reaches it the way invitations do** ([ADR 0013](0013-row-level-security.md)). `CalendarFeeds` has forced row-level security with the household policy and a second, `SELECT`-only policy, `find_by_secret_hash`, which shows the row whose hash equals the transaction-local setting `kungfood.calendar_secret_hash`. `ICalendarFeedRepository.FindHouseholdAsync` sets it, reads the household id and clears it; every later read runs inside that household's own session, so a hash alone reaches one row and nothing else. The message `ReadCalendarFeed` and that port method are in the household-scope allow list with their reasons.
6. **What the feed holds.** The household's planned meals from four weeks before the current week to twelve weeks after it, weeks starting Monday, so 17 whole weeks. "Today" is the date of the injected `TimeProvider` in UTC: an anonymous reader has no device date ([ADR 0051](0051-week-plan-by-hand.md) has the client pass its own), and a window this wide makes a day's difference harmless. The read takes the weeks with `IWeekPlanRepository.ListAsync` and builds them with `WeekPlanRules.View`, so titles, a deleted recipe's kept title, leftovers and who still eats are the plan's own.
7. **The text is a pure function** in the domain, `CalendarFeedText.Write(stamp, meals, roster)`, with no I/O and no library. CRLF line ends; `VCALENDAR` with `VERSION:2.0`, `PRODID`, `CALSCALE:GREGORIAN` and `X-WR-CALNAME`; one all-day `VEVENT` per meal with `UID` `<meal id>@kungfood`, `DTSTAMP`, `DTSTART;VALUE=DATE`, `DTEND;VALUE=DATE` the next day and `TRANSP:TRANSPARENT`. `SUMMARY` is the recipe's title, "Eating out", or "Leftovers: <title>"; a deleted recipe keeps its kept title and its description says so, as the plan does. `DESCRIPTION` has the eaters' names, the scale when it is not 1 written exactly (`3/2`, `2`: the exact `Rational`, no rounding) and the note. A meal marked not cooked is left out. Events are by day, then the plan's own position. TEXT is escaped (`\\`, `\;`, `\,`, line breaks as `\n`, other control characters dropped) and lines are folded at 75 octets by Unicode scalar, never inside a multi-byte character.
8. **The web app: a "Calendar feed" section on `/plan`, below the week** (Added later: see [0088](0088-the-week-at-a-glance.md)), because the feed is the plan seen elsewhere and the plan page is where a member is when they want it; `/account` holds who the household is and how to sign in, not what is planned. Online only. Off: an explanation and "Turn on". Just turned on or replaced: the address in a read-only field with Copy and a `webcal://` Subscribe link, and a sentence that it is shown once. On: "On since <date>", "Make a new address" and "Turn off", each asking first, and a warning that anyone with the address can read the meal plan and that a new address is the cure for one shared by mistake.
9. **HTTP.** `CalendarFeedController` under `/api/households/{h}/calendar-feed`, household member policy: `GET` 200 `{on, turnedOnAt}`, `POST` 201 `{secret, path, turnedOnAt}`, `POST replacement` 200 the same shape, `DELETE` 204. `CalendarController`: `GET /api/calendar/{secret}.ics`. Problems (in [problems.md](../problems.md)): `calendar-feed-already-on`, `calendar-feed-off` (409) and `no-such-calendar-feed` (404).
10. **The archive does not hold it.** A feed is a standing credential, not household content; "Download everything" ([ADR 0042](0042-export.md)) leaves it out, and a restore never turns one on.

## Costs accepted

1. One address per household, shared by everyone in it. Anyone who has it reads the whole plan, with the eaters' names and the notes, and nothing but a new address takes that back.
2. A calendar app polls on its own schedule, so a change in the plan shows after its next poll (the feed asks for 15 minutes); the server does not push.
3. A leaked address works until someone replaces it. Access to the plan is not logged.
4. The current week is counted from the server's UTC date, so for a few hours around midnight it can be a day off for a reader far from UTC. The window is wide enough that no meal near today is missed.
5. A meal is an all-day event: there are no times, so a day with two meals shows two events, and a calendar app may order them its own way.
6. Every read builds the whole window from the database; with at most 84 meals a week and 17 weeks this is small, and the 15 minute cache lets a calendar app ask less.

## Not chosen

1. **A feed per member.** More to leak and to revoke, and the plan is the household's.
2. **A signed or expiring address.** A calendar app cannot refresh it. A random secret that the household can replace is the same protection with less to break.
3. **Storing the secret so it can be shown again.** A stolen database would then hold every household's working address.
4. **A calendar library.** The format needed is a page of rules, and the pure function is tested against them.
5. **Turning on replaces the address when the feed is on.** It would make an old address stop without anyone choosing that.
