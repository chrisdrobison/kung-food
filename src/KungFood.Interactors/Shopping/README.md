# Shopping

The household's one shopping list. Decisions: [ADR 0048](../../../doc/decisions/0048-shopping-list.md), live [ADR 0049](../../../doc/decisions/0049-live-shopping-list.md), offline [ADR 0050](../../../doc/decisions/0050-offline-shopping-list.md), from a week [ADR 0052](../../../doc/decisions/0052-shopping-list-from-a-week.md), MCP changes [ADR 0062](../../../doc/decisions/0062-mcp-shopping-list-changes.md).

## Rules

1. `ShoppingList` (Domain) holds `ShoppingItem`s, each with the catalogue food matched when it was added and its `ShoppingContribution`s (recipe, line text, exact scaled `Quantity`, exact scale). `ShoppingEntries` turns recipe lines and typed text into entries through the catalogue matcher; a linked line with a factor gives its recipe's lines instead, as the outer recipe's share ([ADR 0123](../../../doc/decisions/0123-a-linked-recipes-ingredients-go-on-the-shopping-list.md)).
2. Every change is a pure function in `ShoppingListRules` (merge by food, replace a recipe's share, check, delete, clear), applied inside one `IShoppingListRepository.UpdateAsync`, which locks the list row and raises `Version` by one in the same transaction as every kept change.
3. After a kept change `ShoppingHandlers` calls `ILiveNotices.NotifyChangedAsync(householdId, LiveEntity, version)`. No change means no version step and no notice. Every command answers the whole list.
4. An item's amount is `ShoppingSum` in Kitchen (exact sums per dimension, or one estimated total in grams through `FoodWeigher`), worked out on every read and never stored.
5. Adding twice adds once: `POST .../shopping-list/items` takes an optional client `id`, kept as the contribution's id, and `ShoppingListRules.AddOnce` gives no change when the list already has it.
6. `UpdateShoppingList` (the MCP tool) applies its entries in order with `ShoppingBatch` (Domain) over the same rules in one update: one version, one notice. A batch with a removal and no `confirm` changes nothing and answers the items it would remove.
7. Tables `ShoppingLists`, `ShoppingItems`, `ShoppingContributions`: household id on all three.
8. An amount the household set (`ShoppingItem.ChangedAmount`) stands for the sum while the item's lines that have an amount are the same, also when the item is made anew; otherwise `ShoppingListRules` drops it ([ADR 0177](../../../doc/decisions/0177-the-shopping-list-by-type-or-by-dinner.md)).

## Where things are

`ShoppingListController` serves `/shopping-list`. Web app: `features/shopping/`, `pages/ShoppingPage.vue`, `features/live/` (one connection per session). In the offline store `kung-food-offline` (store `entries`), `shoppingDevice.ts` keeps the list under `shopping:{householdId}` and `shoppingQueue.ts` (pure: enqueue, cancel, apply) a queue of `check`, `add`, `delete` and `amount` under `shopping-queue:{householdId}`. `useShoppingList` applies a change at once and sends or queues it; replays the queue in order on `online`, on every live connection and when the page opens; then reads the list once, re-applies waiting changes over every read, and reads again for a higher version. Sign-out clears both through `onOfflineCleared`. Adding a recipe, removing its share, putting away and emptying the cart are online only. `shoppingTypes.ts` folds the catalogue's aisles into the types the app shows; the API keeps the aisles.
