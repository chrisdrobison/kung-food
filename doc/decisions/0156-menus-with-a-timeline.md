# 0156: Menus with a timeline

Date: 2026-12-20. Status: accepted.

## Context

Issue 502, the first slice of the holiday menus epic (issue 501): a household makes a menu for a special day, puts recipes on it at a scale, and sees when to start each dish counting back from serving. It is shaped like a week plan ([ADR 0051](0051-week-plan-by-hand.md)) but is its own thing: one named day with a clock time, not seven days of meals. Out of scope: the shopping list from a menu, make-ahead steps, reordering dishes, copying a menu, printing, MCP tools, the archive, live updates, offline, putting a menu on the week plan, a guest count, timers, step durations, time zones and sharing a menu.

## Decision

1. **A menu and its dishes.** `Menu` (Domain) is a name of 1 to 80 characters after trimming (not unique), any day and a serving time to the minute with no time zone: the household's own clock. A `MenuDish` is a recipe id, the title copied when it was added and an exact `Rational` scale; it has no foreign key to the recipe. A household has at most 100 menus (`too-many-menus`), a menu at most 30 dishes (`menu-full`), a recipe is on a menu once (`recipe-already-on-menu`). A new dish goes last; there is no reordering.
2. **Pure changes, one write.** `MenuRules` holds every change and refusal as a pure function. `IMenuRepository.UpdateAsync` takes an advisory lock for the menu, gives the menu to the change and rewrites its dishes in one transaction; `AddAsync` takes a lock for the household and refuses past the limit, so two at once cannot pass 100. Every change answers with the whole menu. Tables `Menus` and `MenuDishes` carry `HouseholdId` and cascade from the household, so deleting a household deletes its menus.
3. **The scale is a planned meal's scale.** The command carries the same two parts as `AddPlannedMeal` and `CookLogRules.ScaleOf` reads them; a bad one is `dish-scale-invalid` with the same bounds. There is no second rule.
4. **The timeline is worked out, never stored.** `MenuTimeline.Of` takes the serving date-time and each dish whose recipe exists with its `RecipeListing`. A dish **starts** at serving minus `ShownMinutes` (the total, else prep plus cook, the sum `RecipeListing` already makes) and **starts cooking** at serving minus its cook time when that is known and the shown time is unknown or longer. A dish with neither is untimed. **Serve** ends the list. Entries are ordered by time, then dish order, then a start before a start cooking. An entry can fall on an earlier day. Scale never changes a time. A dish whose recipe is gone has no times and is in neither list. Because it is read from the recipes each time, a changed recipe time shows on the next read.
5. **HTTP.** `GET/POST /api/households/{h}/menus`, `GET/PUT/DELETE .../menus/{id}`, `POST .../menus/{id}/dishes`, `PUT/DELETE .../dishes/{dishId}`; the household member policy. A change answers 200 with the menu (a make answers 201, a delete 204). The serving time travels as `HH:mm` through a converter on the contract, so a time with seconds or text is a 400 before any handler runs. A timeline entry's `at` is a local date-time with no zone (`2026-12-25T12:30:00`). An unknown menu or dish, or another household's, is `no-such-menu` or `no-such-dish` (404).
6. **The web app** (`features/menus/`). `/menus` splits menus into "Coming up" (day on or after the device's today, soonest first) and "Past" (newest first), with no headings when there is nothing past. `/menus/:id` shows the dishes (with the week plan's recipe picker and scale control) and the timeline with day headings only when an entry falls before the serving day, and a line naming the untimed dishes. The side bar has Menus after Plan; on a phone Plan is the current tab under `/menus`, and the plan page's menu gains Menus.
7. **Online only, no live notice, not in the archive.** Other devices see a change on their next read.

## Costs accepted

1. A dish keeps the title it was added with only for when the recipe is gone; a renamed recipe shows its new title.
2. The timeline counts back from stored recipe times only: it does not know that a dish is made ahead, in parallel or in a shared oven, and shows each dish's whole time.
3. Two members changing one menu at once take turns; the last write wins for the same field.
4. The serving time has no time zone, so a menu read on a device in another zone shows the same clock time.
5. Reading a menu with dishes lists the household's recipes and photos, as the week plan does.

## Left for later

Everything the issue lists as not in this slice: the shopping list from a menu, make-ahead steps, reordering, copying, printing, MCP tools, the archive, live updates, offline, putting a menu on the week plan, a guest count, timers, step durations, time zones and sharing.

## Not chosen

1. **A foreign key from a dish to its recipe.** Deleting a recipe would have to delete or block dishes; a gone dish that can be removed is kinder, and the week plan does the same.
2. **Storing the timeline.** It would go stale when a recipe's times change.
3. **A date-time for the serving moment.** The date and the clock time are two inputs in the dialog and sorted that way; one value would invite a time zone this slice does not have.
4. **Reusing the week plan's tables.** A week plan is seven days named by a Monday and rewritten as a week; a menu is one day with a clock time and its own limits.

Added later: see [0189](0189-menus-as-cards-and-bars.md). A menu may say how many people it is for, a dish added with no scale serves them, a recipe with no time beyond its cook time only starts cooking, and both pages are redrawn.
