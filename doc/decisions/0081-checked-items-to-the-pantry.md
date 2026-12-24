# 0081: Checked shopping items to the pantry: the member chooses, one command, the list is left alone

Date: 2026-12-15. Status: accepted.

## Context

Issue 330, after the pantry by hand ([ADR 0079](0079-pantry-by-hand.md)) and the shopping list ([ADR 0048](0048-shopping-list.md)). What a household buys does not reach the pantry unless it is typed again. Out of scope: amounts from the list's quantities, cooking proposing decrements, pantry subtraction when a list is built.

## Decision

1. **One command, `StockFoodsInPantry`**, of 1 to 100 entries, each a catalogue food id and a location id, a food at most once per location (added later: an entry may carry a barcode, see [0142](0142-barcode-scan-into-the-pantry.md)) (`POST /api/households/{h}/pantry/stock`, `HouseholdMember`). Each food becomes `Have` in its location: added last when absent, `Low` or `Out` turned to `Have`, an exact amount already on the stock left as it is. The rule is `PantryRules.StockFoods`, a pure function.
2. **All or nothing, one step.** One refused entry (an unknown food, a location that is not the household's, a repeat) changes none. A request that changes nothing keeps nothing, raises no version and sends no notice; one that changes anything raises `Pantries.Version` once and sends one notice, as every pantry change does (ADR 0079, point 7).
3. **New refusals.** `pantry-entries-invalid` (400) for no entries, more than 100, or a food twice for one location. The unknown food and the missing location reuse `pantry-food-unknown` and `no-such-pantry-location`; another household's location is the same refusal as one that does not exist.
4. **The web app sends food ids it read from the list; the server does not read the shopping list for this.** The member chooses what goes in and where, so the command carries the choice, and the pantry slice does not depend on the list's shape. A list that changed between the sheet and the confirm does not matter: the command names foods, not items.
5. **The list is not changed.** Putting in the pantry and "Clear checked" are two steps the member takes in either order; clearing stays its own action, so a food put in by mistake does not lose its list item and a cleared list does not imply a stocked pantry.
6. **The sheet** (Added later: see [0087](0087-shopping-and-pantry-in-one-line-rows.md): it opens from "Put checked in pantry" in the shopping list's menu, and the sentence that checked foods go in as have is cut) (shopping page, next to "Clear checked", online only, disabled offline as Clear checked is) offers each checked catalogue food once, however many list lines it has, ticked, each with a location select. A location starts as the first one in the household's order that already stocks the food, else the one last chosen in the sheet (kept until the page closes), else the first. A line says how many checked items are not foods and so are not offered. With no location the sheet says so and links to `/pantry`.

## Costs accepted

1. The sheet reads the pantry when it opens, so a location added meanwhile on another device shows only on the next open.
2. A food stocked in several locations starts in the first of them; the member changes it if another is meant.

## Not chosen

1. **The server reads the checked items.** It would make the command a hidden second reader of the list, take the choice of location from the member and stock things the member did not see.
2. **A command per food.** Many versions, many notices and a half-done result when one fails.
3. **Clearing the list in the same step.** Hides a destructive change inside a stocking one.

Added later: see [ADR 0167](0167-own-items-in-the-pantry.md): checked items that are not foods are offered as own items.

Added later: see [ADR 0177](0177-the-shopping-list-by-type-or-by-dinner.md): putting away empties the cart, and the panel says so.
