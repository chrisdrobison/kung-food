# 0153: Nutrition per serving: eight USDA nutrients per 100 g on the foods, worked out exactly from the weights a recipe's lines already have, rounded as a label rounds only when shown

Date: 2026-12-20. Status: accepted.

## Context

Issue 497, the nutrition item of epic 35, on top of the USDA data of [ADR 0046](0046-food-weights.md), the weight view of [ADR 0047](0047-weight-view.md), the household's own weights of [ADR 0130](0130-household-food-weights.md) and the yield of [ADR 0035](0035-yield-times-and-notes.md). A member wants to know roughly what a serving of a recipe holds. The weights of a line, the food it is about and the number of servings are already there; the nutrients are not.

## Decision

1. **The data.** `tools/food-weights` also reads `nutrient.csv` and `food_nutrient.csv` of the same USDA SR Legacy folder and writes `src/KungFood.Domain/Data/food-nutrients.json` beside `food-weights.json`: for each food of `food-usda.json`, the amount per 100 g of up to eight nutrients (`calories` kcal, `fat`, `saturatedFat`, `carbohydrate`, `fiber`, `sugars`, `protein` g, `sodium` mg) as the exact decimal text of the USDA file, foods sorted by id, nutrients in label order, `\n` endings, the same bytes for the same files. A nutrient USDA has no row for is left out: unknown, never zero. The script checks each nutrient id's name and unit in `nutrient.csv` and fails (exit 1) on a mismatch, a row that is not a plain non-negative number or two rows for one food and nutrient.
2. **The foods.** `Food.Nutrients` is a `FoodNutrients` of the Kitchen engine (each value an exact `Rational?`). `FoodSeed` merges the file, refuses a food that is not in the seed, an unknown nutrient and a number that is not a plain non-negative decimal, and the seed hash covers the nutrients. Postgres holds eight nullable `numeric` columns on `Foods` (migration `AddFoodNutrients`), loaded like the other food fields and read into the catalogue; a rerun of the migrator writes nothing.
3. **Which lines count.** A line is counted when its food has nutrients and the line has a weight (`IngredientLine.NutritionGrams`): the weight the line states ("200 g flour", also for a food with no portions) or its estimated weight from the food's portions, the household's own where it set one. A range counts at its low end. A line that links another recipe is not counted, nor one with no amount, to taste or an unknown food.
4. **The arithmetic** is `NutritionCalculator` in the Kitchen engine, `Rational` only: a counted line adds `grams × amount / 100` to each nutrient. A nutrient is partial when a counted line's food has no value for it, and is left out when no counted line has one. Per serving divides by the yield's amount (the low end of "4 to 6"); a recipe whose yield has no amount shows the whole recipe. The amounts stay exact.
5. **The label rounding** is `NutritionLabel`, applied when shown, never to a stored or summed amount, halves rounding up. Calories: under 5 is 0, up to 50 the nearest 5, above the nearest 10. Fat and saturated fat: under 0.5 is 0, under 5 the nearest 0.5, else the nearest 1. Carbohydrate, fiber, sugars and protein: under 0.5 is 0, else the nearest 1. Sodium: under 5 is 0, up to 140 the nearest 5, above the nearest 10. The golden rows are `src/fixtures/kitchen/nutrition/`; there is no TypeScript port, because nutrition does not change with scale and the browser shows the API's numbers.
6. **The API.** `RecipeDetail.nutrition`, absent when no line is counted: `basis` (`serving` or `recipe`), `servings` (not for `recipe`), `counted`, `lines`, `notCounted` (line ids) and `nutrients` in label order, each `{ key, amount, shown, partial }`: `amount` the exact fraction, `shown` the label-rounded text. It is on every `RecipeDetail` whose lines carry their foods: a read, and the answer to a create, update or restore.
7. **The recipe page.** A Nutrition tab beside Method on a wide screen (Method first and selected, Notes under it), and a tab of its own on a narrow screen. Under it one line, "Per serving, from 9 of 12 ingredients." or "Whole recipe, from 9 of 12 ingredients.", with an info button whose popover says the numbers are estimated from USDA averages and the weights in the weight view, lists the lines not counted by their text and, when a nutrient is partial, says what ≥ means. Then a compact list: "Calories 240", "Fat 12 g", "Sodium 480 mg", saturated fat, fiber and sugars indented, a partial value as "≥ 2 g" with the accessible name "at least 2 g".

## Checks

- `tests/KungFood.Kitchen.Tests`: the golden rows for the sums and for every rounding band edge.
- `tests/KungFood.FoodWeights.Tests`: the script on an invented USDA-shaped folder (byte-stable output, a missing nutrient left out, a changed name or unit, a bad or repeated row) and a check that the checked-in files agree.
- `tests/KungFood.Specs`: the seed's nutrients are valid and refused when not; a recipe read counts and does not count the right lines, divides by the yield, uses a household weight, counts a range at its low end, marks a partial nutrient and has none when no line counts.
- `tests/KungFood.Integration.Tests`: the nutrients read back from Postgres equal the seed, and a second migrator run changes nothing.
- `tests/KungFood.Web.Tests`: the `nutrition` field and the OpenAPI golden. Vitest: the section's words, ≥, the not-counted list, and no tab without nutrition.

## Costs accepted

1. The numbers are averages for a plain food, not for the brand or the way a line was cooked; a line whose food is not mapped to USDA (372 of 629 foods) is not counted, and the page says how many were.
2. A weight that is an estimate makes the nutrition an estimate twice over.
3. Changing the seed hash makes the next migrator run rebuild the recipes' food index once.

## Not built

Nutrition in cook mode, print, the MCP tools, the shared cookbook page, the planner or shopping; nutrients beyond the eight (cholesterol, vitamins, minerals); % daily values; a household's own nutrition values or per-food corrections; nutrition of a linked sub-recipe; foods with no USDA mapping; Open Food Facts; a label in the FDA's visual format; scaled totals.

Added later: see [0173](0173-the-recipe-page-and-how-it-went.md): on a wide screen nutrition is a section under Notes, not a tab beside Instructions.
