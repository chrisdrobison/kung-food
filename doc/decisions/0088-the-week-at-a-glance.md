# 0088: The week plan shows the week at a glance

Date: 2026-12-16. Status: accepted.

## Context

Epic 340, issue 345. After [0087](0087-shopping-and-pantry-in-one-line-rows.md) the plan was still one tall column of boxes: seven day boxes, each with a box for every meal and a row of buttons under it, three buttons above them, a sentence for an empty week, one for the day the week went on the shopping list, and the calendar feed as a box under the week. A meal showed no photo or time, so the plan said less than the recipe list did.

## Decision

1. **The header** is the week as the page heading ("14 to 20 December 2026", with "Plan, " for screen readers), icon buttons "Previous week" and "Next week", and "This week" only when another week is open (focus then goes to the heading). **Suggest meals** is the one filled button; **Add to shopping** is secondary; the menu "More for the plan" holds **Calendar feed** and is there in every state. On a phone the heading is one row and the actions another.
2. **Why a button is off** is one muted line under the header, a sentence for each button that is off (`This week is over.`, `This week has no recipe to add.`), each named by the button's `aria-describedby`. Offline the page's one sentence says it and both buttons point at it.
3. **From 1280 px (`xl`) seven columns,** equal and in one outlined block with lines between; today is tinted with the soft primary of the current navigation item and says "Today"; **Add** is at the foot of every column. Narrower, the days are one under the other, divided by a line, no boxes, at most 42 rem wide, today's name in the primary colour with "Today", and Add at the right of the day's name. One DOM serves both; only CSS changes. A day's heading keeps its full name ("Monday 14 December") for screen readers and shows "Mon 14" in a column.
4. **A meal** has no box. It is a photo, the name (a link to the recipe), then one line with the time and the scale ("40 min · 2×"). A recipe with no photo has a neutral tile so the columns line up; eating out and a deleted recipe have none. Leftovers have the photo of the recipe they are of and no time, and say "Cooked on Monday". Who eats (when not everyone), the note and the food warnings stay on the meal, never only in a menu. A menu "More for {name}" holds Cook, Plan leftovers, Edit, Move and Remove (last, danger); a deleted recipe has only Remove.
5. **After the day** "How did it go?", Record it, Did not cook it, the verdicts, and Not cooked with Undo stay on the meal as small buttons, stacked in a column and side by side in the list. None is filled.
6. **The waiting banner** ([0054](0054-how-did-it-go.md)) is one compact line on a sunken ground.
7. **The calendar feed** opens in a dialog from the menu and reads its state only then. The section lost its heading and box, "See your planned meals in a calendar app." and "On since"; the address's shown-once sentence and the anyone-can-read warning stay.
8. **API.** `PlannedMealDetail` gains `photo` and `totalMinutes`, absent when there is none. A recipe meal has its recipe's photo and shown time (`RecipeListing.ShownMinutes`); leftovers have the photo only; eating out and a gone recipe neither. `WeekPlanRules.View` takes the household's recipe listings by id where it took titles; the handler adds the photos to the listings it already reads. The MCP plan tools do not change.
9. **Words.** Cut: the empty-week and "Added to the shopping list on" sentences and the descriptions and repeated lines of the plan dialogs. "Tap a name to take them off a day." is behind an info button beside the heading "Days". "Every day was left out." stays because it says why Add to the plan is off. "{source} is at {scale} now." became the checkbox "Leave the scale as it is (1×)". Dialog titles name the meal: "Change {name}", "Move {name}", "Leftovers of {name}".

## Why

1. A week is read across, and seven days under each other need three screens of scrolling.
2. The photo and time are what a member chooses a meal by, and the recipe list already shows them.
3. Actions that are done once a day sit in a menu; the question about a meal that has passed is easy to miss there, so it stays on the meal.

## Costs accepted

1. A column is about 125 px wide at 1280 px, so a name is cut at three lines and a long verdict wraps.
2. The date a week went on the shopping list is no longer shown; the dialog warns when the week is added again.
3. The calendar feed is two taps away, and a window between 1024 and 1279 px shows the list, not the columns.

## Not chosen

1. **A box for every meal.** Boxes inside a box ate the width a column needs.
2. **Rendering the meals twice, once for each layout.** Two copies drift apart and double the work of every test.
3. **A scrolling row of seven columns on a narrow window.** The week is no longer at a glance when part of it is off screen.

Added later: see [0175](0175-the-week-plan-has-a-shelf-and-a-panel.md). The seven columns lose their block and lines, a meal is one button that opens a panel instead of a link and a menu, Add to shopping moves into the menu on a phone, and "How was it?" stays on the meal.
