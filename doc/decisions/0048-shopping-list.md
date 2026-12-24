# 0048: Shopping list

Date: 2026-12-10. Status: accepted.

## Context

Issue 200, the first slice of the shopping list ([plan 06](../plans/06-shopping-pantry-collaboration.md)). A household fills one list from recipes and by hand, lines of the same food merge into one item, and members check items off in the shop. Out of scope: stores and per-store aisle order, dragging, real-time sync, an offline queue, pantry subtraction, staples, connectors, tombstones, building a list from a plan and moving checked items to a pantry. No AI is involved.

## Decision

1. **One list per household, made on first use.** `ShoppingList` (domain) holds `ShoppingItem`s in the order they were added. An item has an id, an optional catalogue food id, its name, a checked flag, the time it was added and its contributions; it always has at least one. Reading a list nobody used gives an empty one and makes nothing.
2. **A contribution is what one line adds.** `ShoppingContribution`: id, optional recipe id and the recipe's title when it was added, the original line text, the exact amount (a Kitchen `Quantity`: exact or a range, with its unit, or none) and the exact scale. The amount is stored already multiplied by the scale, and the scale is stored beside it, so sums need no multiplication and the scale still says what the member chose. A hand-added item has one contribution with no recipe and scale 1. "To taste" is stored as no amount and an approximate amount as exact.
3. **The food is matched when the line is added, by code, and stored on the item.** The catalogue matcher of [ADR 0044](0044-food-catalogue.md) gives the food from the line's food text (a recipe line's own food, otherwise what the line parser reads). Unlike a recipe, where the food is worked out on every read, the list stores the food id on the item because merging needs a stable key. An item whose food the catalogue no longer has reads as unknown. Never a model.
4. **Merging.** Entries of a known food join the first unchecked item of that food; if every item of that food is checked, or the food is unknown, the entry makes an item of its own. An item's name is the catalogue food's name, or for an unknown food the line's food text (the whole text when the parser reads no food). Unknown lines are never merged, so the same text from two recipes stays two items.
5. **Adding a recipe again replaces its share.** `PUT .../recipes/{id}` first removes every contribution of that recipe (and any item left with none) and then adds the new ones, so a recipe is never counted twice and a change of scale replaces the old amounts. A checked item that only that recipe fed is therefore replaced by an unchecked one. Lines the member left out are not added; an id that is not a line of the recipe is ignored. Recipes are read through the recipe repository, so another household's recipe is `no-such-recipe`.
6. **An item's amount is worked out when read, in C#.** `ShoppingSum` in `KungFood.Kitchen` (golden rows in `src/fixtures/kitchen/shopping/shopping.json`, written first, run by `ShoppingSumTests`; hard rule 8):
   1. A line with no amount adds nothing; the item still lists it.
   2. Amounts all in one dimension (mass, volume, count) add exactly: in their own unit when they share one, otherwise in grams (mass) or millilitres (volume). A range adds low to low and high to high. Not an estimate. The browser shows the exact sum in the member's unit system with the existing display code, so 1 cup and 2 tbsp read "1 cup + 2 tbsp".
   3. When the dimensions differ and every amount is a stated weight or `FoodWeigher` can weigh it from the food's USDA portions ([ADR 0046](0046-food-weights.md)), the result is one total in grams, an estimate (`estimate: true`, `source: "usda"`).
   4. Otherwise one exact sum per dimension, in the order mass, volume, count; the browser joins them with " + ".
   Nothing is rounded before display, and nothing is stored but the contributions. A sum too large for the API's 64-bit fractions is sent as no amount rather than a wrong one.
7. **Aisles.** Items are grouped by the catalogue's `FoodAisle`, in the enum's order (the catalogue has no other order), the unknown ones in a last group with no aisle. Within a group unchecked items come first, then checked ones, each by name.
8. **Commands and query** (slice `Shopping`, one `ShoppingHandlers`): `GetShoppingList`, `AddRecipeToShoppingList` (recipe, scale as numerator and denominator each 1 to 1,000,000, both left out meaning 1, and the line ids to leave out), `AddShoppingItem` (text, 1 to 1000 characters once trimmed), `SetShoppingItemChecked`, `DeleteShoppingItem`, `RemoveRecipeFromShoppingList` (items left with no contribution go; `recipe-not-on-shopping-list` when none is for it; a recipe deleted from the household can still be taken off) and `ClearCheckedShoppingItems`. Each returns the whole list as read.
9. **Storage.** The port `IShoppingListRepository` has two methods: `GetAsync` and `UpdateAsync(householdId, change)`. The adapter makes the list row if missing, locks it (`FOR UPDATE`) so changes of one household run one at a time, reads the list, applies the pure `change` from `ShoppingListRules`, and rewrites the household's items and contributions in that transaction; nothing is kept when `change` gives null. Tables `ShoppingLists` (HouseholdId), `ShoppingItems` (HouseholdId, Id, FoodId, Text, Checked, AddedAt, Position) and `ShoppingContributions` (HouseholdId, Id, ItemId, Position, RecipeId, RecipeTitle, LineText, quantity and range as `numeric` numerator and denominator, Unit, scale as `numeric` numerator and denominator; a check constraint as on recipe lines), foreign keys cascading from `Households`, `ShoppingLists` and `ShoppingItems`. There is no foreign key to recipes or foods: a contribution outlives its recipe and keeps its title. All three tables carry `HouseholdId` with row-level security enabled and forced and the `household_isolation` policy, written in the migration `AddShoppingList`.
10. **HTTP.** `ShoppingController` under `/api/households/{h}/shopping-list`, household member policy: `GET` 200; `PUT recipes/{recipeId}` 200; `DELETE recipes/{recipeId}` 200; `POST items` 200; `PUT items/{itemId}/checked` 200; `DELETE items/{itemId}` 200; `DELETE checked` 200. Problems (in [problems.md](../problems.md)): `no-such-shopping-item` (404), `recipe-not-on-shopping-list` (404), `shopping-scale-invalid` (400), `shopping-text-invalid` (400, `reason` `missing` or `too-long`); a missing recipe is `no-such-recipe`. Another household's list is a separate list, and its items are `no-such-shopping-item`.
11. **The web app** (`features/shopping/`, `pages/ShoppingPage.vue`). Route `/shopping`; the navigation entry "List" (a placeholder) is now "Shopping" in the side bar and the bottom bar, and `/list` redirects. The page groups items under an aisle heading, each item a checkbox, its amount, "For" and the recipes it is for (each with a Remove that takes that recipe off the list), and Delete; an add box; Clear checked; a plain empty state; US or Metric for the amounts, kept on the device. An estimate is shown as the weight view shows it ([ADR 0047](0047-weight-view.md)): `~`, `role="img"` with "about 330 g, estimated", and the same note; the rounding is the metric weight display's, so the issue's 325 g reads `~330 g`. The recipe page has **Add to shopping list**, a dialog with every line ticked at the scale and units chosen on the page, which on success shows a link to the list.
12. **Online only.** The page and the button need a connection; offline the page says so and the button is disabled with the reason, as the cook log's is. Nothing is kept on the device.

## Costs accepted

1. Every change rewrites the household's whole list. Fine for a list of tens of items; a field-level diff is the change if lists grow or sync arrives.
2. A checked item that only one recipe fed is replaced, not kept, when that recipe is added again.
3. An unchecked item can be added next to an existing one of the same food when a checked one is unchecked later; they are not merged afterwards.
4. The list holds an amount in millilitres or grams when units of one dimension differ; the browser turns it back into the member's units, so a result such as "1 cup + 2 tbsp" is the display's reading of an exact number.

## Left for later

Stores, aisle order per store, real-time sync and the offline queue, pantry subtraction, staples, connectors, a list built from a plan, and moving checked items to the pantry.

## Not chosen

1. **Computing the sum in the browser.** The C# engine is the authority (hard rule 8), and weighing needs the food's portions, which the browser does not hold.
2. **Matching the food on every read.** Merging and removal need a key that does not move when the catalogue is updated.
3. **A foreign key from a contribution to its recipe.** Deleting a recipe would silently change what a member is about to buy.

Added later: see [ADR 0123](0123-a-linked-recipes-ingredients-go-on-the-shopping-list.md).

Added later: see [ADR 0177](0177-the-shopping-list-by-type-or-by-dinner.md): the app shows seven types or the dinners, ticked things are in a cart, and an amount can be changed.
