# 0123: A linked recipe's ingredients go on the shopping list: a line with a factor puts its recipe's lines on the list, multiplied exactly, as the outer recipe's share

Date: 2026-12-18. Status: accepted.

## Context

Issue 429, the third slice of epic 29 (sub-recipes). A line that links to a recipe ([ADR 0115](0115-an-ingredient-line-links-to-a-recipe.md)) and has a factor ([ADR 0122](0122-a-linked-recipe-scales-with-its-line.md)) says how much of that recipe the outer recipe uses. A pizza that uses the dough recipe should put flour on the shopping list ([ADR 0048](0048-shopping-list.md)), not an item called "pizza dough". Adding a week ([ADR 0052](0052-shopping-list-from-a-week.md)) builds its entries the same way.

## Decision

1. **`ShoppingEntries.FromRecipe` takes the linked recipes by id** (`IReadOnlyDictionary<Guid, Recipe>`), besides the recipe, its scale, the left-out line ids and the catalogue. The rules ask no store.
2. **A linked line with a factor** whose recipe is among them gives one entry for each ingredient line of the linked recipe, in its order, the amount multiplied exactly by the recipe's scale times the line's factor, through the same entry as any line (catalogue match by code, approximate taken as exact, to taste with no amount).
3. **The contribution belongs to the recipe that went on the list.** Its recipe id and title are the outer recipe's, its line text the linked recipe's line, its scale the factor the line's amount was multiplied by. Removing the outer recipe takes all of it off, and adding it again replaces all of it once.
4. **Any other line goes on as itself**: no link, a link with no factor, or a link whose recipe was not read.
5. **One level.** A linked recipe's own linked lines go on as themselves, scaled with the rest.
6. **Leaving out the linked line leaves out all of its recipe's lines.** The left-out ids are the outer recipe's line ids.
7. **The handlers read the linked recipes.** `AddRecipeToShoppingList` and `AddWeekToShoppingList` read each linked recipe of a line with a factor once per command with `IRecipeRepository.FindAsync`, which is household-scoped, and pass them in. No new port, no migration.
8. **The add dialog says so.** Under a linked line that has a factor: `Adds Pizza dough's ingredients`. A linked line without one shows nothing.

## Costs accepted

1. A recipe that links to a recipe is read once more for each distinct linked recipe, on each add.
2. The list keeps no trace that flour came through the dough; the item shows the outer recipe and the linked recipe's line text.
3. A change to the linked recipe after it was added does not reach the list until the outer recipe is added again, as for any recipe.

## Not built

Pantry fit following a link (in the recipe dialog or "leave out what you have" in the week dialog); ticking or unticking a linked recipe's own lines in the dialog; nested links; eater conflicts; cook mode; "Used in"; MCP tools, archive and import; a guard for two saves that make a loop; showing the linked recipe's title on the shopping list item.

## Not chosen

1. **The linked recipe as its own share on the list.** Removing the outer recipe would not take it off.
2. **Ticking the linked recipe's lines in the dialog.** The left-out ids name the outer recipe's lines; a second set of ids would need a second answer from the API for a first version.
3. **Following nested links.** Walking links needs the loop guard ([ADR 0115](0115-an-ingredient-line-links-to-a-recipe.md), cost 1).

Added later: see [ADR 0165](0165-food-warnings-and-the-pantry-follow-a-linked-recipe.md): "Leave out what the pantry has" for a week, and food warnings, follow a link.
