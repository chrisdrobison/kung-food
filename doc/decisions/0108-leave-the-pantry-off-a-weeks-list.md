# 0108: Leave the pantry off a week's list: the server leaves out the lines the pantry covers with the recipe line rule, and names the foods it left out

Date: 2026-12-17. Status: accepted.

## Context

Issue 392, the last open item of "Shopping list subtracts pantry stock" in epic 25, after the pantry fit on recipes ([ADR 0090](0090-pantry-fit-on-recipes.md)), the shopping list from a week ([ADR 0052](0052-shopping-list-from-a-week.md)) and curated substitutes ([ADR 0092](0092-curated-substitutes.md)). A member who adds a week to the shopping list should not have to buy the rice that is in the cupboard.

## Decision

1. **The server decides.** `AddWeekToShoppingList` gains `LeaveOutPantry` (request `leaveOutPantry`, absent means false, so other callers see no change). The pantry is read only when it is true. The dialog shows no lines, unlike the dialog for one recipe ([ADR 0090](0090-pantry-fit-on-recipes.md), point 5), where the client ticks them; a week has too many lines to choose among.
2. **One line rule.** `WeekPantry.LeftOut` (Domain) leaves out each line that `PantryRules.LineFitOf` says is on hand or a staple; a line to buy and an unrecognised line go on the list. The handler only loads, calls it and passes the ids to `ShoppingEntries.FromRecipe`. A pantry with no food on hand leaves out nothing, staples included, as the fit of a recipe says nothing for such a pantry.
3. **Substitutes are not consulted.** A line that only a substitute covers is bought: the member saw no swap when adding a week, so leaving the line off would hide a purchase the recipe needs.
4. **Staples are left out and not named.** Naming salt and oil on every week would bury the foods that matter. A staple the pantry lists as out everywhere is to buy and goes on.
5. **Low counts as have, and is flagged.** `leftOut` names each food on hand once, in the order the week first uses them, with `low` true when no stock of it is have, so the dialog says "rice (low)" and the member can add it by hand.
6. **The words.** After "Added N recipes to the shopping list." the dialog says "Left out, in the pantry: rice (low), eggs, butter.", food names lower-cased as the recipe fit words do, at most 8 named and then "and N more". The box "Leave out what the pantry has" is ticked and shown only when the pantry holds a food that is not out; when the pantry cannot be read there is no box and `false` is sent.
7. **Amounts are not compared.**

## Costs accepted

1. A food several meals share is left out of all of them, though what is in the house may cover only one.
2. A food counts as on hand whatever the amount, so a pinch of rice leaves out a recipe's two cups.
3. A food that is low is left out, and the member must notice the "(low)" to buy it.
4. A staple that has run out without the pantry saying so is missed, as with one recipe.
5. The pantry is read on every add with the box ticked.

## Not built

Comparing amounts, substitutes keeping a line off the week's list, a preview of the week's lines before adding, choosing lines one by one, remembering the box, an MCP tool that adds a week to the list, and adding a week offline.

Added later: see [ADR 0166](0166-food-warnings-and-the-pantry-follow-a-linked-recipe.md) for the lines of a linked recipe.

Added later: see [ADR 0176](0176-the-list-beside-the-week.md): the week's things are shown before adding and can be left out one by one.

Added later: see [ADR 0167](0167-own-items-in-the-pantry.md): a line an own item covers is left out and named too.
