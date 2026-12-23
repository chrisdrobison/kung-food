# 0090: Pantry fit on recipes: each line is on hand, to buy, a staple or unknown, and "What can I make" orders the list by fewest things to buy

Date: 2026-12-16. Status: accepted.

Added later: see [ADR 0092](0092-curated-substitutes.md): a to-buy line that something on hand can stand in for is a substitute line and is not missing.

Added later: see [ADR 0093](0093-recipes-by-food-due-soon.md): "What can I make" can order by the food due soonest, and a recipe says which of its foods is due soon.

## Context

Issue 354, the first slice of epic 24, after the pantry ([ADR 0079](0079-pantry-by-hand.md)) and the planner's pantry-first setting ([ADR 0083](0083-pantry-first-suggestions.md)). A member should see on a recipe what the pantry has and what is to buy, order the list by what needs least from the store, and add a recipe to the shopping list without the foods already in the house.

## Decision

1. **One rule for a line** (`PantryRules.LineFitOf`, the Domain): *on hand* when its catalogue food is have or low in at least one location; *to buy* when it is not on hand and is not a staple, or is a staple the pantry lists with every stock out (`PantryRules.Out`); *staple* when it is a spice, an oil or fat or a baking staple (`PantryRules.NeverToBuy`) that the pantry does not list; *unrecognised* when the catalogue does not know its food. The planner's `PantryFit` is built on this function, so a staple listed as out now counts there too (a food it counts and a thing to buy); nothing else of the planner changes.
2. **A recipe's fit** (`RecipePantryFit`): the missing foods are the distinct foods of its to-buy lines, in recipe order, by name; the things to buy are the missing foods plus one for each unrecognised line. Lines with no text are left out. Amounts are not compared.
3. **API**, read only, in the pantry slice: `GET /pantry/recipes` (`stocked`, and when it is, each recipe that has lines with `missing` and `unrecognised`) and `GET /pantry/recipes/{recipeId}` (`stocked`, `missing`, `unrecognised` and the fit of each line; a recipe the household lacks is `no-such-recipe`). A pantry with no food on hand is not stocked and says nothing. Reading makes no pantry and sends no notice.
4. **The recipe list** has a toggle "What can I make", kept in the address as `sort=pantry`. The fits are read when it is turned on and once more when the connection returns; until they arrive the list keeps its order. On, the recipes shown are ordered by fewest things to buy, keeping their order within ties, a recipe with no lines last, each card gains its words and the status counts the recipes that need nothing.
5. **The recipe page** reads its fit when it opens, online only, and shows the words above the ingredients and a mark on each line (in the pantry, to buy, check; a staple has none). **Add to shopping list** starts with only the to-buy and unrecognised lines ticked when it has a fit; ticks are decided when the dialog opens.

## Why

One rule in one place means the planner and the recipe page never disagree about what is to buy. Reading the fit apart from the recipe keeps the pantry, which is online only, out of what the device keeps. Ordering, not hiding, keeps every recipe reachable.

## Costs accepted

1. Amounts are ignored: a pinch of rice counts as rice.
2. The marks are as of when the page opened; they do not follow a change to the pantry while it is open.
3. An unrecognised line may well be in the house (water, a brand name), and still counts as a thing to buy and to check.
4. Adding to the shopping list no longer ticks everything by default, so a staple that has run out without the pantry saying so is missed.
5. Every recipe line is matched to the catalogue on each read of the list's fits.

## Not built

Substitutes of any kind, exact amounts covering the recipe, use-by dates and "expiring soon", an MCP tool, live updates of the marks while a page is open, choosing the staples, taking the pantry off a week's shopping list, and marks in cook mode.

Added later: see [ADR 0108](0108-leave-the-pantry-off-a-weeks-list.md): the pantry taken off a week's shopping list.

## Not chosen

1. **Putting the fit on the recipe list and recipe responses.** Those are kept on the device for offline use and the pantry is not, so a kept fit would be stale or wrong.
2. **Hiding the recipes that need shopping.** A household that wants the store sometimes would lose recipes from view; ordering gives the same help without it.

Added later: see [ADR 0167](0167-own-items-in-the-pantry.md): a line the catalogue does not know is on hand when an own item has its words.

Added later: see [0172](0172-the-recipe-list-shows-verdicts-and-filters-on-the-device.md): "Can make now", and the order in the Filters panel, which replace the "What can I make" toggle.

Added later: see [0173](0173-the-recipe-page-and-how-it-went.md): on the recipe page only a line that needs something has a mark, "Low" is one of them, and the words are under the list.
