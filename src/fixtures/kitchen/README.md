# Kitchen golden fixtures

Shared tables that the C# Kitchen engine and the TypeScript port must both pass. These files are the authority: change a row here first, then the code. Each row needs a reason.

The files cover display rounding: US customary volume (`us-volume-*.json`, issue 53), then metric volume, metric mass, US weight, converting between views and counts (issue 54). Each file holds `{ "rows": [ ... ] }`. A test runner reads every `*.json` file in this folder and runs every row.

## Parser rows

`parse/ingredient-lines.json` holds the ingredient line parser rows. They live in a subfolder because the display runners read every `*.json` file directly in this folder. Each row has an `id`, an optional `note`, an `input` (the raw line) and an `expect`:

```json
{"id": "mixed-issue-ac1", "input": "1 1/2 cups flour, sifted", "expect": {"parsed": true, "quantity": {"kind": "exact", "amount": {"n": "3", "d": "2"}, "unit": "cup"}, "food": "flour", "note": "sifted"}}
```

`pack-*` rows: after a count with no unit, an `x`, `X` or `×` followed by a size with a unit is a multiplied pack, read like the parenthesised pack (`2 (400 g) tins`): the count is the quantity, with no unit, the note is the size and container as written, then any other note. The app does not multiply 2 × 400 g, which would be arithmetic on a guess about drained weight. A size with no unit and an `x` with no size read as before. Parser version 2 ([ADR 0025](../../../doc/decisions/0025-model-fallback-for-imports.md), addendum).

`quantity` is left out when the line has none; a `range` adds `to`; `unit` is left out for a count; `note` is left out when there is none. `{"parsed": false}` means no structured parts. The parsed result's original text must equal `input`. Behaviour is described in [the plan](../../../doc/plans/04-measurement-and-scaling.md).

## Servings rows

`servings/servings.json` holds the servings rows, in a subfolder for the same reason. Each has an `id`, a `base` (`amount`, and `to` for a range) and either `wanted` servings or a `factor`. `expect` gives the exact `factor` (for `wanted`), the scaled `amount`, `to` for a range and the `text` shown as a count, or `{"refused": true}` for a zero or negative amount, servings or factor.

## Anchor rows

`anchor/anchor.json` holds the anchor scaling rows, in a subfolder for the same reason ([ADR 0106](../../../doc/decisions/0106-scale-from-an-ingredient.md)); the C# `AnchorScaleTests` and the TypeScript `anchor.test.ts` both read it. Each row has an `id`, an optional `note`, a `line` (a quantity as a display row writes `input`), a `have` (`amount` and an optional `unit` code, none for a count) and an `expect`: the exact `factor` and the `offer`, the multiplier offered for it, left out when nothing is offered; or `{"refused": true}` when there is no factor. The expected values were computed with exact fractions (a pound is 453.59237 g, a US cup is 3785.411784/16 mL), not by the code under test. The rows cover the issue's scenarios, the edge of 10% on both sides, the tie going to the smaller multiplier, the ends of the multiplier list, a factor that is a multiplier already, a range by its low end, approximate, each unit pair, and every refusal.

`anchor/anchor-by-weight.json` holds the rows for a weight on hand against a count or volume line ([ADR 0132](../../../doc/decisions/0132-count-bridge.md)), read by the same two tests. A row has `"by": "weight"` and the line's `lineGrams` (with a `have` that has a unit), or `"by": "each"` and the weight of one, `each`; `line`, `have` and `expect` are as above. The rows cover the issue's scenarios, a range line, each weight unit and every refusal.

## Pan rows

`pan/pan.json` holds the pan size rows ([ADR 0133](../../../doc/decisions/0133-pan-size.md)); the C# `PanScaleTests` and the TypeScript `pan.test.ts` both read it. Each row has an `id`, a `note`, the `recipe` pan and `yours`, each `{"shape": "round" | "square" | "rectangle", "unit": "in" | "cm"}` with a `size` for round and square or a `width` and `length` for a rectangle (exact fractions), and an `expect`: the exact `factor` (your pan's area over the recipe's, π as 355/113, an inch as 2.54 cm) and the `offer`, left out when nothing is offered; or `{"refused": true}` for a size of zero or less. The expected values were computed with exact fractions, not by the code under test. The rows cover the issue's five scenarios, mixed units, a fractional size and every refusal.

## Sub-recipe rows

`sub-recipe/sub-recipe.json` holds the sub-recipe scaling rows, in a subfolder for the same reason ([ADR 0122](../../../doc/decisions/0122-a-linked-recipe-scales-with-its-line.md)); only the C# tests read it, since the browser multiplies the server's factor. Each row has an `id`, an optional `note`, an optional `line` (a quantity as an anchor row writes it, left out for a line with no amount), an optional `food` (the line's food words), an optional `yield` (`amount` and an optional `unit`, the words the linked recipe counts) and an `expect`: the exact `factor`, or `{"none": true}`. The expected values were computed with exact fractions (a pound is 453.59237 g, a US cup is 3785.411784/16 mL), not by the code under test. The rows cover each rule, both dimensions, unit pairs within and across systems, ranges, approximate, plural and `es` matching, the batch rule beating the counted-pieces rule, and every case with no factor.

## Weights rows

`weights/weights.json` holds the food weights rows, in a subfolder for the same reason; only the C# tests read it so far (the TypeScript port is the weight view's slice, [ADR 0046](../../../doc/decisions/0046-food-weights.md)). It has a `foods` object, a set of invented portions for each food key (`{"measure", "preparation"?, "amount", "grams"}`, numbers as `{"n", "d"}` exact fractions), an optional `unsized` object (a food key to the measure it takes an unsized count to mean, like `Food.Unsized`) and `rows`. A row has an `id`, an optional `note`, a `food` (a key of `foods`), a `line` with the `text` the size, piece and preparation words are read from and an optional `quantity` (`kind` `exact` with `amount`, or `range` with `amount` and `to`; `unit` left out for a count) and an `expect`: `grams` (with `to` for a range) and `estimated` (false for a weight the line states), or `{"none": true}`. The expected values were computed with exact fractions, not by the code under test.

## Nutrition rows

`nutrition/label-rounding.json` and `nutrition/totals.json` hold the nutrition rows, in a subfolder for the same reason ([ADR 0152](../../../doc/decisions/0152-nutrition-per-serving.md)); only the C# `NutritionTests` read them, since the browser shows the API's numbers. A rounding row has an `id`, a `note`, a `nutrient` (`calories`, `fat`, `saturatedFat`, `carbohydrate`, `fiber`, `sugars`, `protein`, `sodium`), an exact `amount` and an `expect` of `shown`, the text a label shows. The rows cover both edges of every band of every nutrient and halves rounding up. A totals row has an `id`, a `note`, optional `servings`, `lines` (each its `grams` and `per100`, the nutrients a food has per 100 g as exact fractions) and an `expect`: the nutrients in label order with their exact `amount` and `partial`; a nutrient no line has is left out. The expected values were worked out by hand with exact fractions, not by the code under test.

## Weight view rows

`weight-view/weight-view.json` holds the weight view rows, in a subfolder for the same reason ([ADR 0047](../../../doc/decisions/0047-weight-view.md)); the C# Kitchen tests and the TypeScript `fixtures.test.ts` both read it. Each row has an `id`, an optional `note`, an `input` quantity (as in a display row), an optional `weight` (`grams` and optional `gramsTo` as exact fractions: what the API gives for the stored amount), a `scale` and an `expect` of `text` (an estimate begins with `~`) and `estimate`. The test is: scale the quantity and the weight by `scale` and show the line by weight. The rows cover each of the four rules (stated weight, volume under one US tablespoon, estimated weight, no weight), ranges, kilograms, the tablespoon boundary on both sides and exactly at it, scaling across it and the issue's acceptance cases. `weight-view/weight-view-ounces.json` holds the same kind of row with `"view": "us"`: the weight shown in ounces and pounds, and the fallback lines as the US view shows them (issue 304). A row with no `view` is in grams.

## Scale mode rows

`scale-modes/scale-modes.json` holds the scale mode rows, in a subfolder for the same reason ([ADR 0129](../../../doc/decisions/0129-scale-modes-discrete-and-sublinear.md)); the C# `ScaleModeDisplayTests` and the TypeScript `scaleModes.test.ts` both read it. Each row has an `id`, a `note`, an `input` quantity (as in a display row), a `scale`, a `mode` (`linear`, `discrete`, `sublinear`, `fixed` or `toTaste`), an optional `view` (`us` by default, `metric`, or `weight` for the weight view in grams), optional `names` for a count, an optional `weight` (`grams`, the estimate for the stored amount, read in the weight view only) and an `expect` of `text` (the line as shown, an estimate beginning with `~`) `tasteAndAdjust` and an optional `notScaled` (false when absent). The expected values were worked out by hand. The rows cover the issue's scenarios, a factor of exactly 1 and just above 1, a factor below 1, a zero amount, to-taste, a whole result, a range (a collapsing one, one with both ends whole), approximate, a line with a unit, the metric view and the weight view with and without an estimate, and fixed and to-taste lines ([ADR 0131](../../../doc/decisions/0131-fixed-and-to-taste-scale-modes.md)).

`scale-modes/line-modes.json` holds the rule that gives a line its mode ([ADR 0131](../../../doc/decisions/0131-fixed-and-to-taste-scale-modes.md)); the C# `LineScaleModeTests` and the TypeScript `scaleModes.test.ts` read it. Each row has an `id`, a `note`, the food's `foodMode`, the line's `lineNote` (or null) and the `expect`ed mode: every phrase on its own, whole-word boundaries, "more" and "extra", both lists matching, and a line with no note.

## Row

```json
{
  "id": "issue-ac2-three-quarter-cup-halved",
  "note": "Why this row exists. Optional.",
  "input": { "kind": "exact", "amount": { "n": "3", "d": "4" }, "unit": "cup" },
  "scale": { "n": "1", "d": "2" },
  "tolerance": { "n": "1", "d": "20" },
  "expect": {
    "kind": "exact",
    "low": {
      "form": "measure",
      "exact": true,
      "terms": [
        { "amount": { "n": "1", "d": "4" }, "unit": "cup" },
        { "amount": { "n": "2", "d": "1" }, "unit": "tbsp" }
      ]
    },
    "text": "¼ cup + 2 tbsp"
  }
}
```

The test is: build the quantity from `input`, multiply it by `scale`, display it in `view` with `tolerance`, and compare with `expect`. Two optional row fields: `view` is `us` (the default, so old rows are unchanged) or `metric`; `names` is `{ "singular": "clove", "plural": "cloves" }` and is used only to render text for counts.

- **Fractions** are `{ "n": "...", "d": "..." }`, numerator and denominator as strings so large values survive JavaScript. Readers should also accept JSON integers. Fractions are not reduced in the files; compare by value.
- **`input.kind`** is `exact`, `approximate`, `range` or `toTaste`. A `range` also has `to`, the high end, in the same unit. `toTaste` has no `amount` or `unit`.
- **`input.unit`** is a unit code: `tsp`, `tbsp`, `floz`, `cup`, `pt`, `qt`, `gal`, `cup-us-legal`, `ml`, `l`, `cup-metric`, `g`, `kg`, `oz`, `lb`. Leave it out for a count (an amount with no unit). US volume units are exact multiples of a teaspoon (1, 3, 6, 48, 96, 192, 768).
- **`view`** is the unit system the quantity is shown in. A quantity is converted within its dimension, then rounded for that system. Volume is never converted to weight.
- **`tolerance`** is the largest allowed relative error, `|measure - amount| / amount`, as a fraction. Default is 1/20 (5%); leavening and spices use 3/100 (3%). A measure exactly on the edge is accepted. It applies to US volumes, and to metric volumes under a tablespoon, which show in teaspoons; other metric, weight and count rows ignore it but still carry it.
- **`expect.low`** is the displayed amount (the low end for a range). `expect.high` is present only for a range. Neither is present for `toTaste`.
- **`form`** is `measure` (one or two terms) or `pinch` (no terms, used below 1/8 tsp, 1/8 oz, half a millilitre and half a gram).
- **`terms`** are at most two, largest first, each an exact amount and a unit code (no unit for a count). `exact` is true when the terms add up to the scaled amount with no rounding. Metric terms use `ml` or `l`, `g` or `kg`: the amount of a `l` or `kg` term is in litres or kilograms.
- **`text`** is the display text. Rules: unicode fraction glyphs joined to the whole number (`1½`), `cup` for one or less and `cups` above one, terms joined with ` + `, `a pinch`, `to taste`, a prefix `about ` for approximate, and `low to high` for a range (the unit is named once when both ends are one term in the same unit, as in `1 to 2 tsp`). Units print as `mL`, `L`, `g`, `kg`, `oz`, `lb`. US volumes, weights and counts never contain a decimal point. Litres and kilograms print up to three decimals with trailing zeros dropped (`1.5 L`, `1.025 kg`).
- **Count text** is the amount, then the noun from `names` when given: singular when the amount is above 0 and up to 1 (`1 clove`, `½ clove`), plural otherwise (`0 cloves`, `1½ cloves`). A range takes its noun from the high end. Without `names`, only the amount prints. Counts never put the noun in the structured result.

## Decisions recorded here

- Tolerances are 1/20 (default) and 3/100 (strict). See the `snap-tolerance-*` rows.
- A quarter teaspoon scaled by 0.4 is `a pinch`, not 1/8 tsp. See `plan-quarter-tsp-times-0.4`.
- A metric view of a volume under 1 tbsp (14.787 mL, exclusive) shows teaspoons, whatever unit the volume is stored in, with the US teaspoon rounding and no tablespoon or cup terms. See the `view-tsp-*`, `view-tbsp-*` and `mlv-*tsp*`, `mlv-14*` rows. From 1 tbsp up, metric steps follow the plan: mL 1 to 30, 5 to 100, 10 to 250, 25 above; g 1 to 10, 5 to 100, 10 to 500, 25 above. The band comes from the exact amount, the value rounds to the nearest step with halves up, and a rounded value of 1000 or more switches to L or kg (so 1000 mL shows as `1 L`). See the `*-band-edge` rows.
- Litres and kilograms keep the same 25 step, so they can print `1.025 L`.
- US weight: ¼ oz steps under 1 oz, ½ oz steps from 1 oz to 1 lb, whole ounces from 1 lb. Amounts on a quarter pound, and exact thirds of a pound, show in pounds (`¾ lb`, `⅓ lb`, `1⅓ lb`) whatever unit they were written in. Otherwise under a pound shows ounces and above shows `1 lb + 5 oz`. Under 1/8 oz is a pinch.
- Counts round to the nearest half, halves up, never to zero for a nonzero amount, and are marked not exact. See the `count-*` rows.

## Shopping rows

`shopping/shopping.json` holds the shopping sum rows, in a subfolder for the same reason ([ADR 0048](../../../doc/decisions/0048-shopping-list.md)); only the C# tests read it (the browser makes no sums). It has a `foods` object of invented portions as in `weights/weights.json` and `rows`: an `id`, an optional `note`, a `food`, `lines` (each a `text` and an optional `quantity`, already scaled) and an `expect` of `parts` (quantities as in the weights rows, in the order mass, volume, count) and `estimate`. The expected values were computed with exact fractions.
