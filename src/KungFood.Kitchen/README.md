# KungFood.Kitchen

The Kitchen engine: exact quantities, unit conversion within a dimension, display rounding, and parsing an ingredient line. It is the authority for quantity maths ([hard rules 4 and 8](../../CLAUDE.md#hard-rules)).

## References

Nothing: no project and no package. The allow-list in `DependencyRules` (`tests/KungFood.Architecture.Tests`) and the package-purity rule enforce it.

## Rules

1. Amounts are `Rational` values, so stored quantities stay exact. Rounding happens only in the display types (`QuantityDisplay`, `UsVolumeDisplay`, `MetricDisplay`, `UsWeightDisplay`, `CountDisplay`).
2. The TypeScript port in [`src/web/src/kitchen/`](../web/src/kitchen/index.ts) must pass the same golden tables as this engine: [`src/fixtures/kitchen/`](../fixtures/kitchen/README.md). Change the fixtures first.

3. `IngredientLineParser.Parse` reads free text into a `ParsedIngredientLine` (quantity, unit, food, note, and the original text). It uses this engine's `Unit` table and `Rational`, and never throws; unreadable text gives no parts. `IngredientLineParser.Version` names the rules a recipe's provenance records; raise it whenever the parsing rules change. After a count with no unit, `x 400g tins chickpeas` (also `×`, `X`, `2x400g`) is a multiplied pack: the count stays the quantity and the pack (`400g tins`) goes in the note, as `2 (400 g) tins` already did; the app never multiplies it. `1-1/2` is a mixed number, `1-2` a range, and `2-inch` a size (no quantity). `ParseAmount` reads a text that is one amount on its own (`1 1/2`, `½`, `2.5`) into an exact fraction, and `FindUnit` resolves a unit name as the parser reads it; the import's model fallback uses both to turn a model's copied text into numbers, so the model produces none ([ADR 0025](../../doc/decisions/0025-model-fallback-for-imports.md)). The rules are in [the plan](../../doc/plans/04-measurement-and-scaling.md) and the golden rows in `src/fixtures/kitchen/parse/`.

4. `ServingsScale.CalculateFactor` gives the exact factor for wanted servings over a yield's amount and refuses a zero or negative amount; `Scale` scales a yield (a range by the same factor) and `Text` shows it as a count. Golden rows: `fixtures/kitchen/servings/` ([ADR 0035](../../doc/decisions/0035-yield-times-and-notes.md)).

5. `AnchorScale.CalculateFactor(line, have, haveUnit)` gives the exact factor for an amount on hand over a line's amount (a range counts its low end), converted within one dimension, or nothing for to taste, a zero line, an amount on hand of zero or less or two dimensions; `Offer(factor)` gives the multiplier to offer (¼, ⅓, ½, ⅔, ¾ and every half from 1 to 10) when it is within a tenth of the factor and not the factor itself, the smaller of two equally near. Golden rows: `fixtures/kitchen/anchor/` ([ADR 0106](../../doc/decisions/0106-scale-from-an-ingredient.md)). `CalculateFactorByWeight(line, have, haveUnit, lineGrams)` and `CalculateFactorByEach(line, have, each)` give the factor for a weight on hand against a count or volume line, by the line's weight or by what one weighs, with nothing for a line that is itself a weight ([ADR 0132](../../doc/decisions/0132-count-bridge.md)).

6. `SubRecipeScale.CalculateFactor(line, lineFood, yieldAmount, yieldUnit)` gives the exact factor that makes a linked recipe produce what a line asks for, or nothing: a weight or a volume over a yield in the same dimension (the yield's unit words read with `IngredientLineParser.FindUnit`), else a count of batches (food starting `batch`, `batches`, `recipe` or `recipes`) is its own factor, else a count over the yield's amount when the yield's unit words are in a row in the food (each matching ignoring case and a final `s` or `es`). A range line counts its low end; the caller passes the yield's low end. There is no TypeScript port: the browser multiplies the server's factor. Golden rows: `fixtures/kitchen/sub-recipe/` ([ADR 0122](../../doc/decisions/0122-a-linked-recipe-scales-with-its-line.md)).

## Where things go

A flat folder, one type per file: `Quantity.cs`, `Rational.cs`, `UsVolumeDisplay.cs`.

## Food weights

`FoodWeigher.Weigh(quantity, lineText, portions)` turns a line's amount into grams from a food's `WeightPortion`s (measure, preparation, amount, grams), exactly, or returns nothing ([ADR 0046](../../doc/decisions/0046-food-weights.md)). A weight unit gives its grams; a volume picks the portion by the preparation words of the line (`PortionPreparations`) and its own unit or the largest measure; a count picks the piece or size word it names, else the food's own default for an unsized count (the optional `unsizedCount` argument; `large` for an egg), else `medium`, else the only count portion; a range gives a range; to taste or an unknown unit gives nothing. `PortionMeasures` and `PortionPreparations` are the fixed lists the weights script and the domain check against. `LineReader` is internal. The fixtures are in `src/fixtures/kitchen/weights/`. There is no TypeScript port: the web app scales the weight the API gives ([ADR 0047](../../doc/decisions/0047-weight-view.md)).

## Weight view

`WeightViewDisplay.Display(quantity, estimate, scale[, units])` shows a line by weight and returns a `WeightViewAmount` (the displayed quantity, whether it is an estimate, and its text, which begins with `~` for an estimate): a stated weight or a volume under one US tablespoon after scaling or a line with no estimate as `QuantityDisplay` shows it in the metric view; otherwise the estimate (a `FoodWeight`, as the API gives it, for the stored amount) multiplied by the exact scale and shown with `MetricDisplay.RoundMass`. An estimate under half a gram would show as a pinch, so the line falls back to the metric view. With `UnitSystem.Us` as the units the weight is shown in ounces and pounds (`UsWeightDisplay`) and every fallback line as the US view shows it; the default is grams and the metric view. The golden rows are `src/fixtures/kitchen/weight-view/*.json`, which the TypeScript `displayWeightView` also passes.

`ScaleModeDisplay.Display(quantity, factor, mode, view)` shows a scaled line by its `ScaleMode` (Linear, Discrete, Sublinear, Fixed, ToTaste): a discrete count that scales to a fraction shows the whole numbers around it as a range, and `ScaleModeDisplay.ShouldTasteAndAdjust(quantity, factor, mode)` says whether a sublinear line scaled up should say so ([ADR 0129](../../doc/decisions/0129-scale-modes-discrete-and-sublinear.md)); a fixed line is shown as written and `ScaleModeDisplay.IsNotScaled` says so, and a to-taste line reads `to taste`; `LineScaleModeResolver.ResolveScaleMode(foodMode, note)` takes a line's mode from its note over its food's ([ADR 0131](../../doc/decisions/0131-fixed-and-to-taste-scale-modes.md)). `WeightViewDisplay.Display` takes a mode for a count that falls back to showing as a count. The golden rows are `src/fixtures/kitchen/scale-modes/*.json`, which the TypeScript `displayByScaleMode`, `shouldTasteAndAdjust`, `isNotScaled` and `resolveScaleMode` also pass.

## Shopping sums

`ShoppingSum.Sum(lines, portions, unsized)` adds up the lines that want one food and returns a `ShoppingAmount` ([ADR 0048](../../doc/decisions/0048-shopping-list.md)): exact sums per dimension (their own unit when shared, else g or mL), or one estimated total in grams when the dimensions differ and every amount can be weighed through `FoodWeigher`, else one sum per dimension. No amount or to taste adds nothing. Golden rows: `src/fixtures/kitchen/shopping/shopping.json`.

## Nutrition

`NutritionCalculator.Total(lines, servings)` adds up what counted lines hold ([ADR 0153](../../doc/decisions/0153-nutrition-per-serving.md)): each `NutritionLine` is grams and a food's `FoodNutrients` per 100 g (each of the eight `Nutrient`s optional), the sum is `grams × amount / 100` per nutrient, divided by the servings when given, in label order, with a `Partial` mark when a counted line's food has no value for the nutrient and nothing for a nutrient no line has. `NutritionLabel.FormatAmount(nutrient, amount)` rounds an amount as a label does, for display only, halves up, and gives the text (`240`, `2.5`). There is no TypeScript port: the browser shows the API's numbers. Golden rows: `src/fixtures/kitchen/nutrition/`.

## What a recipe takes from a stock

`PantryUseCalculator.Calculate(held, lines, portions[, unsizedCount])` ([ADR 0104](../../doc/decisions/0104-what-is-left-after-cooking.md)) takes what a recipe's lines (already scaled) use off a stock's exact amount and answers a `PantryUseAmount` (used in the stock's own unit, left, and whether it is an estimate) or nothing when it cannot be worked out. A line counts its low end; the same dimension is converted exactly; otherwise `FoodWeigher` weighs the line (and, for a stock kept by volume, the stock) and the result is an estimate. A plain count takes only a counted line, not one counted in parts of the item (`LineReader`'s piece word). What is left is exact unless its denominator is above 1000, then the nearest thousandth (`PantryUseCalculator.RoundToThousandth`). The browser does not repeat it, so there is no TypeScript port and no golden fixture; `PantryUseTests` are the check.

## Tests

```
./build.ps1 Test-Kitchen
```
