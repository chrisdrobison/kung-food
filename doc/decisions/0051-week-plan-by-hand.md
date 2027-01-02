# 0051: Week plan by hand

Date: 2026-12-11. Area: planning. Status: accepted.

## Context

Issue 207, the first slice of the week plan ([plan 05](../plans/05-ai-mcp-and-planning.md)). A household plans its meals for a week by hand: a recipe at a scale, or eating out, on a day, with who eats and a note. Out of scope: the planner (filter, score, solve, explain), a plan as a proposal, swap, lock and accept, leftovers as paired meals, a shopping list from a plan, the "How did it go?" prompt, live updates, a calendar feed and MCP tools. No AI is involved.

## Decision

1. **One plan per household and week, named by its Monday.** `WeekPlan` (domain) is a Monday and its `PlannedMeal`s. Monday because ISO 8601 starts the week there, and the date names the week without doubt. The date is a calendar date (`DateOnly`, `yyyy-MM-dd`), never a timestamp with a zone, so no time zone can move a meal to another day. A date that is not a Monday, or is before 1900-01-01 or after 2999-12-27, is `week-invalid` (400).
2. **The server never decides what today is.** The plan stores and reads dates only. The one read that needs a date, the next planned day of a recipe, takes the caller's own date as `from`.
3. **An unplanned week reads as an empty week.** `GET` answers 200 with no meals and makes nothing. The first change makes the row.
4. **A planned meal is a recipe at an exact scale, or eating out.** `PlannedMeal`: id, day (one of the week's seven), position, kind (`Recipe` or `EatingOut`), recipe id and title, scale, eater ids and a note. A recipe meal has a recipe id and an exact `Rational` scale above 0, numerator and denominator each at most 1,000,000 (as the shopping list's scale). Eating out has no recipe and scale 1. A recipe and a kind that do not go together are `planned-meal-kind-invalid`. The note is trimmed and at most 200 characters, and null when nothing is left. A day holds at most 12 meals (`plan-day-full`, 409). Positions in a day run from 0 without gaps; every change closes a gap.
5. **Eaters are kept as ids.** There is no foreign key. Leaving the eaters out when planning means every eater the household has now; an empty list, a repeated id and an id not in the household are `planned-meal-eaters-invalid`. When read, ids of eaters who have since left are dropped, and `everyone` is worked out against the household as it is now, so a meal planned for everyone stays for everyone only while the same people are there. A meal whose eaters have all left shows none.
6. **The recipe's title is kept on the planned meal.** The title is copied when the meal is planned; the recipe id has no foreign key, as a shopping contribution keeps its recipe's title ([ADR 0048](0048-shopping-list.md)). Deleting a recipe leaves its meals. A read gives the recipe's current title, or the kept one with `recipeGone` true when the recipe is gone, and the web app then offers only Remove and move for it. Every recipe that still exists has a Cook link on its meal. A recipe of another household is `no-such-recipe`.
7. **Every change answers the whole week.** Commands and queries (slice `Planning`, one `PlanningHandlers`): `GetWeekPlan`, `AddPlannedMeal` (to the end of a day), `ChangePlannedMeal` (scale, eaters, note), `PlacePlannedMeal` and `RemovePlannedMeal`. Each change returns the week as read, with the household's eaters. A meal that is not in that week of that household is `no-such-planned-meal` (404).
8. **One call moves and reorders.** `PlacePlannedMeal` takes a day and a position counted without the meal itself; a position past the end puts it last, below 0 is `planned-place-invalid`. The same call reorders inside a day and moves to another day.
9. **The next planned day is its own read.** `GET /api/households/{h}/recipes/{id}/planned?from=yyyy-MM-dd` answers the first day on or after `from`, in any week, on which the household planned the recipe, or none. It is not part of the recipe read, because the recipe is cached for offline use and the answer depends on the caller's date. A recipe that does not exist is `no-such-recipe`.
10. **Storage.** The port `IWeekPlanRepository` has `GetAsync`, `UpdateAsync(householdId, monday, change)` and `NextPlannedAsync`. `UpdateAsync` takes an advisory lock for the household and week, so changes to one week run one at a time, reads the plan, applies the pure `change` from `WeekPlanRules`, and rewrites that week's meals in the transaction; nothing is kept when `change` gives null. Tables `WeekPlans` (HouseholdId, Monday) and `PlannedMeals` (HouseholdId, Monday, Id, Day, Position, Kind, RecipeId, RecipeTitle, scale as `numeric` numerator and denominator, EaterIds, Note), migration `AddWeekPlans`, cascading from `Households` and `WeekPlans`. There is no foreign key to recipes or eaters. Both tables carry `HouseholdId` with row-level security enabled and forced and the `household_isolation` policy.
11. **HTTP.** `WeekPlansController` under `/api/households/{h}`, household member policy: `GET week-plans/{monday}` 200; `POST week-plans/{monday}/meals` 200; `PUT week-plans/{monday}/meals/{mealId}` 200; `PUT week-plans/{monday}/meals/{mealId}/place` 200; `DELETE week-plans/{monday}/meals/{mealId}` 200; `GET recipes/{recipeId}/planned` 200. Problems (in [problems.md](../problems.md)): `week-invalid`, `planned-place-invalid`, `planned-meal-kind-invalid`, `planned-meal-scale-invalid`, `planned-meal-note-too-long`, `planned-meal-eaters-invalid` (all 400), `plan-day-full` (409) and `no-such-planned-meal` (404).
12. **The web app.** (Added later: see [0088](0088-the-week-at-a-glance.md)) Route `/plan`: a week at a time, the days in order, each meal with its title, scale, eaters and note, a Cook link and Remove; meals are added from a recipe search or an eating-out entry, or with **Plan this** on a recipe, and are moved to a day and a place in it through a Move dialog, which works by mouse, touch and keyboard. There is no dragging, and the days run down one column at every width. Offline, a week already on screen stays, with every change switched off.
13. **Online only, no live updates.** The page needs a connection and nothing is kept on the device. The change does not send a live notice ([ADR 0049](0049-live-shopping-list.md)).
14. **The archive does not hold it.** "Download everything" ([ADR 0042](0042-export.md)) holds recipes, kept versions, photos and cookbooks with a manifest. It holds neither the cook log nor the shopping list, and it does not hold week plans. Adding plans to the archive is a follow-up, with those two.

## Costs accepted

1. Every change rewrites the week's meals. Fine for at most 84 meals; a diff is the change if a week grows or sync arrives.
2. Two members editing one week see each other's changes only on reload, and the last change wins on a meal both touched.
3. A meal planned for everyone is for whoever is in the household when it is read, not who was there when it was planned.
4. A deleted recipe leaves a meal that can only be removed or moved.
5. Week plans are not in the archive, so Download everything does not give them back.

## Left for later

The planner slices (issue 19): the plan as a proposal, the solver, explanations, swap, lock, accept, and leftovers as paired meals. After them: a shopping list from a plan (issue 20), "How did it go?" (issue 18), live updates, the calendar feed (issue 22) and MCP tools (issue 21).

## Not chosen

1. **A timestamp with a zone for the day.** A meal for Tuesday dinner would move with the zone of whoever reads it.
2. **The server's own idea of today.** It does not know the household's time zone; the client passes its date.
3. **A foreign key from a meal to its recipe.** Deleting a recipe would silently empty the household's week.
4. **Separate calls to move and to reorder.** One call with a day and a position does both, and cannot leave a gap.
5. **A per-meal row lock.** Positions in a day depend on the other meals, so the week is the unit that is locked.

Added later: see [0174](0174-tonight-is-the-first-page.md). The web app keeps the weeks it reads, and Tonight shows them with no connection.

Added later: see [0175](0175-the-week-plan-has-a-shelf-and-a-panel.md). The plan is filled from a shelf of dinners, and a change to a meal is saved without a Save button.

Added later: see [0692](0692-leftovers-and-something-else.md). A meal can also be something else the member names.
