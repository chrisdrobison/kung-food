# KungFood.Kitchen.Tests

Tests of the Kitchen engine: the golden tables, and property tests over scaling, conversion and display.

## References

`KungFood.Kitchen` only, plus TUnit and CsCheck. The golden tables are in [`src/fixtures/kitchen/`](../../src/fixtures/kitchen/README.md) and are copied beside the test build.

## Rules

1. The golden tables are shared with the TypeScript port. Change a row there first, with a reason ([hard rule 8](../../CLAUDE.md#hard-rules)).
2. A fixture file is read as a whole: `KitchenFixtures` runs every row of every `*.json` file in the folder.
3a. `ServingsFixtures` reads `fixtures/servings/`; `ServingsScaleTests` runs its rows and refusals.
3. `ParserFixtures` reads the parser rows in `fixtures/parse/`; `IngredientLineParserTests` runs them, and `IngredientLineParserPropertyTests` checks that arbitrary text never throws.

## Where things go

`UsVolumeDisplayTests.cs` for table-driven display rows, `DisplayBoundsPropertyTests.cs` for a property, `KitchenGenerators.cs` for the CsCheck generators. `FoodWeigherTests.cs` runs the rows of `fixtures/weights/weights.json` and the properties of the weighing rules (`WeightFixtures.cs` reads them, `WeightFixtureRow.cs` is a row; [ADR 0046](../../doc/decisions/0046-food-weights.md)).

`NutritionFixtures` reads `fixtures/nutrition/` and `NutritionTests` runs its rounding and totals rows ([ADR 0153](../../doc/decisions/0153-nutrition-per-serving.md)).

## Run

```
./build.ps1 Test-Kitchen
```
