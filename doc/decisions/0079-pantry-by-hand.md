# 0079: The pantry by hand: locations, stock as have, low or out, live like the shopping list

Date: 2026-12-15. Status: accepted.

## Context

Issue 327, the first slice of the pantry ([plan 06](../plans/06-shopping-pantry-collaboration.md), "Pantry"). Nothing records what is in the house. The plan's decisions stand: locations are the household's own, one food can be stocked in several, stock is fuzzy (have, low, out) with an exact amount opt-in, and the pantry is a soft signal that never blocks a recipe. Out of scope: photo, barcode and receipt capture; moving checked shopping items in; cooking proposing decrements; pantry subtraction on the shopping list; pantry fit; shelf life and expiry (added later: use-by dates are built, see [ADR 0091](0091-use-by-dates.md)); MCP pantry tools; an offline copy and queue; a note on an item; the household export.

## Decision

1. **One aggregate per household, replaced as a whole.** `HouseholdPantry` (Domain) holds `PantryLocation`s in the household's order, each with its `PantryStock`s. `PantryRules` are pure functions that give a `PantryChange`: the pantry to keep, a refusal (`PantryProblem`), or nothing to keep. Each is applied inside one `IPantryRepository.UpdateAsync`, which makes the pantry row on first use, locks it, hands over the pantry and keeps what the rule returns, as the shopping list does ([ADR 0048](0048-shopping-list.md)).
2. **A location** has a name of 1 to 40 characters once trimmed, unique in the household ignoring case (the column is `citext` with a unique index, so a race cannot add two). A new household has none. Locations are added last, renamed (changing only the case of its own name is allowed), reordered by sending every id once in the order wanted (`PUT .../pantry/locations/order`; anything else is `pantry-order-invalid`) and removed. Removing a location removes its stock with it, in one change; the app asks first when the location holds stock and says so. The API does not ask.
3. **A stock** is a catalogue food id in a location with a state, `Have`, `Low` or `Out`, stored as text. A food is in a location once (`pantry-food-already-stocked`, also a unique index) and may be in several locations. The food is not a foreign key: the catalogue is shared and may change under the pantry, so a view names a food the catalogue lost by its id. A food id the catalogue does not have is `pantry-food-unknown`; the handler checks it against `IFoodCatalogue` before the change.
4. **An optional exact amount** is a `Quantity.Exact` from Kitchen: a numerator and a denominator, each above 0 and at most 1,000,000,000, and a unit code the catalogue of units knows, or none for a count. Stored as `numeric` numerator, denominator and unit, never a float, never rounded (hard rule 4); 1.5 kg is 3/2 kg. No amount arithmetic is done in this slice. A range, an approximate amount or "to taste" is not an amount here.
5. **Finding a food by name** is the foods search the app already has (`GET .../foods?q=`, the eaters' foods use it): the page lists catalogue foods and the member picks one, so a command always carries the catalogue id and no text is matched by the pantry.
6. **Reading and changing.** Nine endpoints under `/api/households/{h}/pantry` (Added later: see [0087](0087-shopping-and-pantry-in-one-line-rows.md): a tenth moves a stock to another location) ([`PantryController`](../../src/KungFood.Web/Controllers/PantryController.cs)), all `HouseholdMember`, each answering the whole pantry: stock by food name inside each location, locations in the household's order. Foods sort by name ignoring case.
7. **Live, as the shopping list** ([ADR 0049](0049-live-shopping-list.md)). `Pantries.Version` goes up by one in the same transaction as every kept change; the handler then calls `IHouseholdNotices.ChangedAsync(household, LiveEntity.Pantry, version)` and the SignalR notice is `{entity: "pantry", version}`. The pantry is read version first, as the list is. A rule that finds nothing to change (a state already held, the same order, the same name) keeps nothing, raises no version and sends no notice. The page re-reads on a higher version and on every (re)connect.
8. **Online only.** The page keeps no copy on the device and no queue; offline it says it needs a connection. The shopping list's offline design ([ADR 0050](0050-offline-shopping-list.md)) is the way to add one later.
9. **Households apart** (hard rule 5): every row carries `HouseholdId` and the context's query filter and write check apply; another household's location or stock id is the same refusal as one that does not exist.
10. **Not in the household export.** The archive holds recipes, versions, photos, cookbooks and the cook log; the shopping list and the week plan are not in it either. The pantry is left out the same way, and the roadmap item says so.

## Costs accepted

1. Every change rewrites the household's locations and stock, and every notice costs each device one read of the whole pantry. Fine for a household's pantry; patches are the change if it grows. There is no cap on locations or foods yet.
2. The unique name index is case-insensitive by `citext` (lower case), the rule by `InvariantCultureIgnoreCase`; they agree on ordinary names.
3. An amount is not checked against the food's dimension (flour in litres is accepted): the pantry is a soft signal.

## Not chosen

1. **Row-by-row tables with a change per row.** Whole-aggregate replacement gives one lock, one version and one rule set, as the list does, at the price of rewriting on each change.
2. **A reorder by one location and a position.** Sending every id is idempotent and has one refusal.
3. **Matching typed text to a food in the command.** Two ways to find a food, and a wrong match would stock the wrong thing; the member picks.

Added later: cooking proposing what is left is built, see [ADR 0104](0104-what-is-left-after-cooking.md).

Added later: see [ADR 0166](0166-own-items-in-the-pantry.md): a stock may also be an own item, the member's words, which changes points 3 and 5.
