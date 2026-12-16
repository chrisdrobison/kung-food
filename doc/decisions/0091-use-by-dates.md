# 0091: Use-by dates: a stock may carry one, and the planner prefers meals that use food in time, by week points that never outweigh a wish

Date: 2026-12-16. Status: accepted.

Added later: see [ADR 0093](0093-recipes-by-food-due-soon.md): "What can I make" and the recipe page now use the dates, to say which food is due soon and to order by it.

## Context

Issue 356, in epic 25 and the groundwork for "expiring soon" in epic 24. The pantry ([ADR 0079](0079-pantry-by-hand.md)) lists foods and says nothing of when they must be used by, and the pantry-first setting ([ADR 0083](0083-pantry-first-suggestions.md)) prefers recipes with little to buy, whatever the food's age. A household that finds chicken thighs due on Thursday wants Suggest meals to cook them by then. The week solver ([ADR 0076](0076-the-week-solver.md), points 6 and 7 and the addendum for issue 311) already holds week points that depend on the other meals of the week; this uses the same place.

## Decision

1. **The date.** A `PantryStock` has an optional `UseBy`, a calendar day with no time. It belongs to the stock, so one food may have a date in each location. It can be set only on a stock that is have or low. Marking a stock out clears it, and marking it have again does not bring it back; moving a stock and `StockFoodsInPantry` keep a date that is there; adding a stock sets none.
2. **The rule.** `PantryRules.SetUseBy(pantry, stockId, useBy)` takes a day from 2000-01-01 to 2100-12-31, or none to clear it. A past date is allowed (a packet found late). A date outside the range, or on a stock that is out, is `PantryProblem.UseByInvalid` (`pantry-use-by-invalid`, 400). The date a stock has, or none on a stock with none, changes nothing and sends no notice. `PUT /pantry/stock/{stockId}/use-by` with `{ "useBy": "2026-12-18" }` answers the whole pantry, and each stock in the answer gains `useBy` when it has one.
3. **What the planner reads.** Only when the setting is "Use the pantry" or "Avoid the store" does the handler pass `PantryRules.UseByDates(pantry, today)`: for each catalogue food that is have or low somewhere, `FoodUseBy` with its soonest date from today on (or none) and the last day it is on hand (the latest of its dates, or none when a stock of it has no date). "Shop freely" reads no pantry, so it answers as before. `PantryRules.OnHand` is unchanged and the recipe page and the recipe list do not look at dates.
4. **On hand, per night.** A food is on hand on a night when it is on hand and its last day is none or not before that night. `PantryFit` is therefore worked out for each recipe and night, and the night points of the pantry setting, its phrase and the alternates use the night's fit. A food dated Thursday and nowhere else is to buy on Saturday.
5. **Foods to use up.** A food whose soonest date falls from today to the Sunday of the week asked for. A date after the week, or before today, makes none.
6. **Week points.** A meal on day D earns for each food to use up that it uses with D on or before the food's date and that no other meal of the week uses on a day on or before the date: 6 points for "Use the pantry" and 20 for "Avoid the store", for at most 3 foods a meal. The other meals are the planned meals, the kept picks and the picks before it (`WeekProposalScoring.ForUsingUp`, added where the solver adds `ForJoining` and `ForPreferences`, for the beam and for the alternates). So the first meal that uses the food in time earns and a later one does not, and a planned meal that already uses it leaves nothing to earn. A leftovers night neither earns nor uses. These are week points and stay under the 100 of a wish; nothing touches `NightRules`, `PlanCheck`, `validate_plan` or `commit_week_plan`.
7. **The cut.** For each of the 8 foods to use up with the soonest dates (ties by food id), the 5 best candidates that use it, on nights up to its date, are always among a night's candidates, beside the 40 best and the kinds a wish asks for. Nothing is added when no food has a date, so the answers that exist do not change.
8. **The words.** After a wish's phrase and before the pantry phrase, inside the limit of 3: "Uses the chicken thigh by Thursday", or "Uses the chicken thigh by Thursday and the spinach by Friday" (food names in lower case, soonest first and then by name, at most 2). A pick says it only for foods it earned for. An alternate says it against the rest of the week. A kept pick has no reasons, as before.
9. **The page.** The row's menu has "Set use-by date", or "Change use-by date" when it has one, unless the stock is out. It opens a form in the row, like the amount's, with a date field "Use-by date of Milk", Save, Clear when there is a date, and Cancel; opening one form closes the other. Under the name, in small type, by the device's date: "Use-by date was 12 Dec" (past), "Use by today" and "Use by tomorrow" (caution tone), "Use by Friday" (2 to 6 days ahead), "Use by 18 Jan" (later, with the year when it is not this year). The past date is in the bad tone, the others muted. The words are one pure function in `features/pantry/pantryUseBy.ts`.
10. **The MCP tool** `propose_week_plan` says in its text that the pantry setting also prefers meals that use food before its use-by date. Nothing else of the tools changes.
11. **Storage.** A nullable `date` column `UseBy` on `PantryStocks`.

## Why

A date on the stock, not on the food, because the same food bought twice has two ages and lives in two places. A past date is allowed because the date is what is printed on the packet. Points, not a rule, because a household that wants a meal the week does not need to use the food and a wish must still win ([ADR 0077](0077-preferences-for-the-week.md)); week points, not night points, so that two recipes with the same food do not both earn and the solver can see the meals around them. Only the first meal earns for a food so that one dated food pulls in one recipe, not every recipe that has it. The cut, as for the kinds of a wish, so that 40 better recipes cannot hide the one that uses the food.

## Costs accepted

1. Moving a stock to the freezer keeps its date, though frozen food lasts longer. The household changes it.
2. A food counts once however much there is: a meal that uses a pinch of a dated food earns the same as one that uses all of it.
3. "Chicken" and "chicken thigh" are two foods, so a meal with chicken breast does not use up chicken thigh.
4. The recipe page and "What can I make" do not look at dates yet, so a food past its date is still on hand there.
5. The points, 6 and 20 and the cap of 3, are a guess, not measured on a real household's week.
6. "Shop freely", the default, ignores dates.
7. A member who has two stocks of a food, one dated and one not, sees the food on hand every night, since the undated one has no last day.

## Not built

Sorting recipes by "expiring soon" and the recipe page's marks by date (epic 24), a default shelf life by food, reading a date from a photo, asking for a date when a food is added, reminders, pantry-first as the default, MCP pantry tools, and taking the pantry off the shopping list.

## Not chosen

1. **A date as a hard rule.** A recipe that does not use the food could never be proposed, and a night could be forced to a meal nobody wants.
2. **A shelf life guessed for each category.** A guess that is wrong spoils food or wastes a meal, and the household knows the date on its own packet.
3. **Night points for a dated food.** Every recipe with the food would earn, so a week could fill with the one food; week points let only the first meal earn.
