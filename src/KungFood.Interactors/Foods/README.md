# Foods

The catalogue of known foods and what they weigh. Decisions: [ADR 0044](../../../doc/decisions/0044-food-catalogue.md), [ADR 0046](../../../doc/decisions/0046-food-weights.md), [ADR 0047](../../../doc/decisions/0047-weight-view.md). The tables are in [the Postgres README](../../DataSources/KungFood.DataSources.Postgres/README.md).

## Rules

1. The catalogue is reference data shared by every household: `src/KungFood.Domain/Foods/foods.json`, embedded and read by `FoodSeed` into a `FoodCatalogue`. The port `IFoodCatalogue` takes no household; `PostgresFoodCatalogue` and `KungFood.Testing.InMemoryFoodCatalogue` implement it.
2. A match is never stored on a recipe. `FoodCatalogue.Match` is pure; the Recipes handlers (Get, Create, Update, Restore) set `IngredientLine.KnownFood` on each read.
3. The migrator (`LoadFoodCatalogueAsync`) upserts the seed on every run. When the seed's hash changed it rebuilds the food columns of every search document (`RecipeSearch.FoodLineIds`, `FoodNames`, `FoodVector`, `FoodText`, otherwise written by `KeepSearchableAsync`).
4. `food-weights.json` is written by `tools/food-weights` from USDA files and the mapping `food-usda.json`. Do not edit it by hand. `Food.Unsized` and `Food.ScaleMode` (optional `scaleMode`, absent is Linear) are curated in `foods.json`.
5. `KungFood.Kitchen.FoodWeigher` (pure) gives a `FoodWeight` or nothing; `IngredientLine.EstimatedWeight` calls it and the API carries it as `weight` (`grams`, `gramsTo`, `source: usda`, `estimate: true`). It is not ported to TypeScript: the web app only scales the API's grams (`kitchen/weightViewDisplay.ts`, mirrored by `KungFood.Kitchen.WeightViewDisplay`, golden rows in `src/fixtures/kitchen/weight-view/`).
6. `SearchFoods` (`FoodsHandlers`, `FoodsController`) searches the in-memory catalogue by any name, at most 20.

## Where things are

Web app: a matched line has `data-food-id`. The weight view is `UnitView`, the third choice of `unitOptions`, kept by `useRecipeView`; `Ingredient.weight` comes from `recipeFromApi`; `IngredientAmount.vue` marks an estimate, and `RecipeView` and `CookMode` show the one note.
