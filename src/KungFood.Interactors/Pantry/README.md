# Pantry

The household's one pantry: locations it names itself and the foods stocked in them. Decision: [ADR 0079](../../../doc/decisions/0079-pantry-by-hand.md), after the shopping list ([ADR 0048](../../../doc/decisions/0048-shopping-list.md), live [ADR 0049](../../../doc/decisions/0049-live-shopping-list.md)).

## Rules

1. `HouseholdPantry` (Domain) holds `PantryLocation`s in the household's order, each with its `PantryStock`s (catalogue food id, `StockState`, optional exact `Quantity`). Every change is a pure function in `PantryRules` that gives a `PantryChange`: the pantry to keep, a `PantryProblem`, or nothing.
2. A change is applied inside one `IPantryRepository.UpdateAsync`, which locks the pantry row and raises `Version` by one in the same transaction as every kept change. A refusal or an unchanged pantry keeps nothing, raises nothing and sends no notice.
3. After a kept change `PantryHandlers` calls `IHouseholdNotices.ChangedAsync(householdId, LiveEntity.Pantry, version)`. Every command answers the whole pantry as `PantryView`: stock by food name inside each location.
4. A location name is 1 to 40 characters once trimmed and unique in the household ignoring case. A food is in a location once. Removing a location removes its stock; asking first is the app's job.
5. An amount is a numerator and a denominator above 0 (at most 1,000,000,000) and a known unit or none. It is stored exactly and never worked on here. A food id must be in the catalogue (checked in the handler), and is not a foreign key.
6. Putting foods in the pantry from the shopping list is one command, `StockFoodsInPantry` (1 to 100 entries of food and location, each food once per location): each becomes `Have`, added when absent, an exact amount left as it is, all or nothing, one version step and one notice only when something changed. The command carries food ids the app read from the list; the pantry never reads the list and never changes it ([ADR 0081](../../../doc/decisions/0081-checked-items-to-the-pantry.md)).
7. Photos of a shelf are read by a model through `ProposePantryFoodsFromPhotos` and only propose: one to three JPEG, PNG or HEIC photos of at most 20 MB, made upright as for the photo import, go with the capability `ReadPantryPhoto`; `PantryPhotoReading` (Domain) keeps at most 60 names, matches each to one catalogue food with `FoodCatalogue.Match`, and gives back the rest as plain text. Nothing is stored, and the member's confirm is `StockFoodsInPantry` ([ADR 0082](../../../doc/decisions/0082-pantry-from-a-photo.md)).
8. Moving a stock is `MovePantryStock` (a stock id and a location id): the stock keeps its id, state and amount and goes last in the target location. A food the target already holds is `pantry-food-already-stocked`, a stock or location that is not the household's is `no-such-pantry-stock` or `no-such-pantry-location`, and moving to the location it is in keeps nothing ([ADR 0087](../../../doc/decisions/0087-shopping-and-pantry-in-one-line-rows.md)).
9. Tables `Pantries`, `PantryLocations`, `PantryStocks`: household id on all three.

## Where things are

`PantryController` serves `/pantry`. Web app: `features/pantry/`, `pages/PantryPage.vue`, `features/live/` (entity `pantry`). Online only: nothing is kept on the device.
