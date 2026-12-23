# 0093: Recipes by food due soon: "What can I make" can order by the soonest use-by date, and each recipe says which of its foods is due

Date: 2026-12-16. Status: accepted.

## Context

Issue 360, the third slice of epic 24, after the pantry fit ([ADR 0090](0090-pantry-fit-on-recipes.md)), use-by dates ([ADR 0091](0091-use-by-dates.md)) and substitutes ([ADR 0092](0092-curated-substitutes.md)). A household that finds yogurt due on Friday wants the recipes that use it first.

## Decision

1. **Due soon.** A food is due soon when it is have or low somewhere and its soonest use-by date from today on is today or one of the next 6 days: `PantryRules.DueSoon(pantry, today)`, on `UseByDates`, with `DueSoonDays = 7`. A date already past is never due soon; another stock of the food with a later date can be.
2. **Today.** `GET /pantry/recipes` and `GET /pantry/recipes/{recipeId}` take a required `today` (`yyyy-MM-dd`, 400 without it) from the caller's own device, as the week plan does.
3. **A recipe's foods due soon.** `useSoon` on each fit: the foods of the recipe's own lines, once each, soonest first and then by name, each with its `name` and `useBy`. Staples with a date count. The food a substitute would use does not. Nothing else of the fit changes.
4. **The order.** "What can I make" has an "Order" choice: "Fewest to buy" (`sort=pantry`) or "Use soon" (`sort=expiring`). "Use soon" orders by the soonest date of the recipe's foods due soon, then by more such foods, then as "Fewest to buy" does. Recipes with no food due soon come after, as "Fewest to buy" orders them. The chip is pressed for both and turns both off.
5. **The status.** "2 recipes use food due in the next 7 days.", "1 recipe uses food due in the next 7 days.", "No recipe uses food due in the next 7 days."
6. **The words.** On a line of their own under what is to buy, on the card and on the recipe page: "Use yogurt by Friday", "Use yogurt today", "Use yogurt by tomorrow", and with more foods only the soonest is named: "Use yogurt by Friday and 2 more soon". The rules are pure functions in `features/pantry/pantryFit.ts`.

## Why

Seven days, today counted, so that a weekday names exactly one day. The client's date, because the server does not know the household's day. The date before the number to buy because the member asked for that order. A choice inside "What can I make" and not a second chip, because both orders read the same fit and the same read serves them. The window is a rule of the Domain, so the server decides what is due and the page only words it.

## Costs accepted

1. A food past its date still counts as on hand on a recipe.
2. A pinch of a dated food counts as using it.
3. "Chicken" and "chicken thigh" are different foods, so a recipe with one does not use the other up.

## Not built

Treating a food past its date as to buy on recipes, a mark by date on each ingredient line, reminders, a default shelf life, an MCP tool, similar foods and a model's suggestion.

## Not chosen

1. **Sending every date and letting the browser decide the window.** The rule would live outside the Domain, and the planner and the page could disagree.

Added later: see [0172](0172-the-recipe-list-shows-verdicts-and-filters-on-the-device.md): "Use soon" is chosen in the Filters panel.
