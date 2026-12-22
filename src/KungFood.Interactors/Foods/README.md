# Foods

The catalogue of known foods and what they weigh. Decisions: [ADR 0044](../../../doc/decisions/0044-food-catalogue.md), [ADR 0046](../../../doc/decisions/0046-food-weights.md), [ADR 0047](../../../doc/decisions/0047-weight-view.md), [ADR 0130](../../../doc/decisions/0130-household-food-weights.md). The tables are in [the Postgres README](../../DataSources/KungFood.DataSources.Postgres/README.md).

## Rules

1. The catalogue is reference data shared by every household: `src/KungFood.Domain/Data/foods.json`, embedded and read by `FoodSeed` into a `FoodCatalogue`. The port `IFoodCatalogue` takes no household; `PostgresFoodCatalogue` and `KungFood.Testing.InMemoryFoodCatalogue` implement it.
2. A match is never stored on a recipe. `FoodCatalogue.Match` is pure; the Recipes handlers (Get, Create, Update, Restore) set `IngredientLine.KnownFood` on each read.
3. The migrator (`LoadFoodCatalogueAsync`) upserts the seed on every run. When the seed's hash changed it rebuilds the food columns of every search document (`RecipeSearch.FoodLineIds`, `FoodNames`, `FoodVector`, `FoodText`, otherwise written by `KeepSearchableAsync`).
4. `food-weights.json` is written by `tools/food-weights` from USDA files and the mapping `food-usda.json`. Do not edit it by hand. `Food.Unsized` and `Food.ScaleMode` (optional `scaleMode`, absent is Linear) are curated in `foods.json`.
5. `KungFood.Kitchen.FoodWeigher` (pure) gives a `FoodWeight` or nothing; `IngredientLine.EstimatedWeight` calls it and the API carries it as `weight` (`grams`, `gramsTo`, `basis`, and `source: usda` with `estimate: true` or `source: household` with `estimate: false`). It is not ported to TypeScript: the web app only scales the API's grams (`kitchen/weightViewDisplay.ts`, mirrored by `KungFood.Kitchen.WeightViewDisplay`, golden rows in `src/fixtures/kitchen/weight-view/`).
6. A household's own weights ([ADR 0130](../../../doc/decisions/0130-household-food-weights.md)): `SetHouseholdFoodWeight` and `RemoveHouseholdFoodWeight` keep them through `IHouseholdFoodWeightRepository`; the Recipes handlers that read the household's own recipe call `Recipe.WithHouseholdWeights` after `WithKnownFoods` (`RecipeReading`), and the merge into the food's portions is `KungFood.Kitchen.HouseholdPortions.Merge`. A new read of a household's own recipe does the same; the shared view of another household's recipe, the shopping list, the pantry and the planner do not. The plausibility rule is `HouseholdFoodWeights.Check`.
7. `SearchFoods` (`FoodsHandlers`, `FoodsController`) searches the in-memory catalogue by any name, at most 20.
8. Nutrition ([ADR 0153](../../../doc/decisions/0153-nutrition-per-serving.md)): a food's `Nutrients` (eight values per 100 g from `food-nutrients.json`, loaded into `Foods`) and `Recipe.Nutrition` need no handler of their own. Any read that puts the catalogue's foods on a recipe's lines (`RecipeReading`) gives the recipe its nutrition, using the weights the lines show, the household's own included, and `RecipeMapping.ToDetail` sends it. The sums are `NutritionCalculator` and the label rounding `NutritionLabel`, both in Kitchen.

## Where things are

Web app: a matched line has `data-food-id`. The weight view is `UnitView`, the third choice of `unitOptions`, kept by `useRecipeViewSettings`; `Ingredient.weight` comes from `recipeFromApi`; `IngredientAmount.vue` marks an estimate (and, on the recipe page only, is the button that opens `CorrectWeightDialog`), and `RecipeView` and `CookMode` show the one note, only while a line is a USDA estimate.
