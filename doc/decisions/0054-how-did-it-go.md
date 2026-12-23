# 0054: How did it go?

Date: 2026-12-11. Status: accepted.

## Context

Issue 213, a slice that joins the week plan ([ADR 0051](0051-week-plan-by-hand.md), [0053](0053-leftovers-in-the-week-plan.md)) to the cook log ([ADR 0045](0045-cook-log.md)). After a planned recipe meal's day the plan asks one question, "How did it go?", and the answer is a cook log entry. The planner will later learn from these verdicts and from the time since a recipe was last cooked, so this comes before the solver. No AI is involved. Out of scope: a notification, a badge or a prompt outside `/plan`, verdicts for leftovers or eating out, using verdicts to plan.

## Decision

1. **The link lives on the entry.** `CookLogEntry.PlannedMealId` is nullable. `CookLogEntries.PlannedMealId` is a nullable `uuid` with no foreign key and a unique index on `(HouseholdId, PlannedMealId)` where it is not null, so one planned meal has at most one entry. Deleting the entry un-answers the meal with nothing else to do, and the cook log stays the one record of what was cooked. The migration is `AddPlannedMealOutcome`.
2. **Recording names the meal by its week and id.** `POST .../recipes/{r}/cook-log` takes an optional `plannedMeal` of `{week, mealId}`. The week is named because a meal is found through its week's plan, and that needs no new lookup by meal id on the plan port. The cost is that a wrong week reads as not found. Before saving, `RecordCookLogEntry` checks that the meal exists in the household's plan for that week, is a recipe meal, is a meal of this recipe, and has no entry yet. It does not compare the meal's day with the date given: the member may correct the date. Refusals, in [problems.md](../problems.md): `no-such-planned-meal` (404, also for another household and for a week that has no such meal), `week-invalid` (400), `planned-meal-not-a-recipe-meal` (409), `planned-meal-other-recipe` (409), `planned-meal-already-recorded` (409). The unique index is the backstop if two members record at once.
3. **Skipped lives on the meal.** `PlannedMeal.SkippedAt` is a nullable timestamp (`PlannedMeals.SkippedAt`). `WeekPlanRules` has the pure rules: `ProblemWithSkipping` (only a recipe meal; skipping only on its day or after), `Skip` (keeps the first time if already skipped) and `Unskip`. `PUT week-plans/{monday}/meals/{mealId}/skipped` takes `{skipped, today}` and answers the whole week. Skipping a meal that has an entry is `planned-meal-already-recorded`; skipping an earlier day than `today` allows is `planned-meal-in-the-future` (409). Undoing a skip that is not there changes nothing.
4. **Recording against a skipped meal clears the skip,** in the same use case, after the entry is kept. The page does not offer Record it on a skipped meal; this only keeps a stale device from leaving a meal both cooked and skipped. A meal with an entry reads cooked whatever `SkippedAt` says.
5. **The outcome is computed when the week is read.** Each meal carries `outcome`: `None`, `Cooked` (the entry id, its date and its verdicts, as the cook log has them now) or `Skipped`. The handler asks the cook log port once for the entries of the week's recipe meals (`ListForPlannedMealsAsync`), so there is no query per meal. A deleted entry reads as `None` again and a changed entry shows changed. Eating out and leftovers are always `None`.
6. **"Today" comes from the device.** The server never decides what day it is, as ADR 0051 says. The skip call carries the client's date, and whether a meal asks is decided on the page.
7. **What asks, and what does not.** A meal asks when it is a recipe meal, its recipe is not gone, its day is today or earlier on the device and its outcome is `None`. A meal in the future, eating out, leftovers and a meal whose recipe was deleted never ask. The server does not compute this per meal.
8. **The banner counts on the page, not on the server.** (Added later: see [0088](0088-the-week-at-a-glance.md)) The current week's page also reads last week (the existing read) and counts the meals that ask in both, with the same rule as the rows, so there is one place that knows what asking is and no new endpoint. It says how many are waiting and links to last week only when last week has some. If last week cannot be read the banner counts this week alone and says so by not naming last week. Other weeks show no banner.
9. **Removing a planned meal keeps its entry.** There is no foreign key and the entry is the record of a meal that was eaten. The recipe still shows it; the dangling `PlannedMealId` is harmless.
10. **Cook mode's "I cooked this" does not link.** Cooking from the plan and tapping "I cooked this" in cook mode makes an entry with no planned meal, so the meal still asks. The member answers it on the plan, and the page then offers the form with the meal's day and scale filled in. Linking from cook mode needs the plan to know which meal cook mode was opened from.
11. **The web app.** `PlannedMealRow` shows the question with Record it and Did not cook it, then Cooked with a chip per verdict (the cook log's words and tones) or Not cooked with Undo. Record it opens the existing `CookLogDialog` with the meal's day, its scale and a row for each planned eater; others can be added from a select. Saving reads the week again, so the row changes without a reload. Offline, every new control is off like the rest of the plan.

## Costs accepted

1. A member who taps "I cooked this" in cook mode and then also answers the meal on the plan makes two entries; the plan does not notice an entry made without the link.
2. The banner reads two weeks each time the current week opens.
3. A wrong week in the record call is `no-such-planned-meal`, the same as a meal that is gone.
4. Two members recording the same meal at the same moment get one entry and one error that reads as a server failure, because the index refuses the second.
5. The skip date is the device's own, so a phone with a wrong clock can skip a meal a day early or late.

## Left for later

A prompt outside `/plan`, linking from cook mode, verdicts for leftovers and eating out, using verdicts and the time since a recipe was cooked in the planner (issue 19), and archive of the cook log.

## Not chosen

1. **The link on the planned meal.** Removing and re-adding meals rewrites the week, and deleting the entry would have to reach into the plan.
2. **An outcome stored on the meal.** It would drift from the cook log whenever an entry is changed or deleted.
3. **A server count of waiting meals.** It would repeat the rule for what asks, which the page needs anyway.
4. **Matching a meal to an entry by recipe and date.** Two cooks of a recipe on one day would be ambiguous.

Added later: see [0174](0174-tonight-is-the-first-page.md). Tonight asks outside the plan, and cook mode answers a planned meal.

Added later: see [0175](0175-the-week-plan-has-a-shelf-and-a-panel.md). "Did not cook it" is in the "How was it?" panel, and "Not cooked" is undone from the meal's panel.
