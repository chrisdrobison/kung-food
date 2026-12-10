# Measurement and scaling

## Goal

Scaled amounts must read the way a cook would write them: fractions, not decimals; measures that exist in a kitchen drawer; teaspoons promoted to tablespoons to cups as amounts grow. A recipe can be scaled by servings, by a factor, or from the amount of one ingredient the user actually has (the chicken package is 2.3 lb, the recipe wants 1.5 lb). Volume can be shown as weight, using educated density values that are honest about their confidence.

## Decisions

- **Own `Quantity` model in the core.** Pure C#: exact amount (our own `Rational` over `BigInteger`; small enough that the Fractions package is not needed, and it keeps a third-party type out of the public API), unit, kind (Exact, Range, Approximate, ToTaste), dimension (volume, mass, count, length, temperature). UnitsNet stays out of the domain and may serve as a cross-check in tests only.
- **Store what the author wrote.** Original text plus parsed exact quantity. Scaling and rounding happen at display time; nothing rounded is saved.
- **Exact arithmetic throughout.** Unit factors are exact rationals of mL or g (US cup = 3785.411784 / 16 mL). The US legal cup (240 mL) and metric cup (250 mL) are separate units.
- **Scale modes per food:** Linear, Discrete, Sublinear, Fixed, ToTaste. Sublinear results carry a "taste and adjust" flag instead of being silently reduced. Pan size scales by area. Oven temperature never scales. Cook time gets a warning, not a number.
- **Servings scaling (issue 172, [ADR 0035](../decisions/0035-yield-times-and-notes.md)):** the factor is the wanted servings over the yield's amount, exact (`ServingsScale.Factor`, golden rows in `fixtures/kitchen/servings/`). A range yield scales by its low end. The view's Servings stepper and the factor choices set each other; a factor that no choice stands for is shown in words.
- **Three scale entry points:** servings, factor, anchor ingredient (factor = have / recipe amount, exact, with an optional "snap to a sensible multiplier").
- **Unit systems** (US customary, metric, by weight) are per-user display preferences, overridable per recipe view. The model handles the Australian 20 mL tablespoon, fl oz vs oz, sticks of butter, and cans with fixed package size.
- **Food master is foundational, Phase 1.** First slice built ([ADR 0044](../decisions/0044-food-catalogue.md), issue 192): a catalogue of foods with other names, category and aisle, written for the project, matched to ingredient lines by code and used by search; densities, USDA ids and the rest below are not built except what a food's portions give: the second slice ([ADR 0046](../decisions/0046-food-weights.md), issue 196) took what a cup, a spoon or one of 257 foods weighs from USDA SR Legacy by a script (`tools/food-weights`), kept as exact portions (measure, preparation, amount, grams) on the food, and the Kitchen engine's `FoodWeigher` turns a line's quantity into grams, which a recipe read carries as an estimated `weight`. The TypeScript port and the weight view are the next slice. Seeded from USDA FoodData Central (CC0), plus a curated overlay (aliases, aisle, package sizes, unit weights, prefers-weight). LLM-estimated densities fill the long tail, are shown as estimates, and can be corrected per household. Open Food Facts (ODbL) lives in a separate layer. The same master serves pantry matching, substitutions, aisle grouping and later nutrition.
- **AI proposes data, never arithmetic.** The engine is pure and deterministic.
- **Phasing.** Phase 1: Quantity, parser integration, servings/factor scaling, US and metric, practical rounding. Phase 2: anchor scaling, weight view, scale modes, pan sizes. Phase 3: nutrition, user-corrected densities shared back.

## How display rounding works

Take the exact scaled amount and convert it to the base unit (tsp for US volume). Pick the unit ladder step that fits the size: under 1 tbsp use tsp; from 1 tbsp up to 3 tbsp use tbsp; from 4 tbsp (¼ cup) use cups. Then look for a single real measure within tolerance of the exact value, across all steps, so 2.9 tsp becomes 1 tbsp. The candidate sets are the measures people own: ⅛, ¼, ½, ¾, 1, 1½, 2, 2½ tsp; 1, 1½, 2, 3 tbsp; ¼, ⅓, ½, ⅔, ¾, 1 cup, then every quarter and third step above a cup. An eighth of a cup is shown as 2 tbsp, and 1½ tsp stays in teaspoons. Tolerance is the largest relative error, |measure - amount| / amount, and a measure exactly on the edge is accepted. The default is 5% (1/20); leavening and spices use 3% (3/100). Pints, quarts and gallons are not used yet: they need a liquid flag on the food, so large amounts stay in cups.

If no single measure fits, try a compound of at most two terms, largest first: a quarter-or-third cup lead with ½, 1, 1½, 2 or 3 tbsp, or 1, 2 or 3 tbsp with ⅛ to 2 tsp. Take the closest one within tolerance. Below ⅛ tsp the output is "a pinch"; 0.12 tsp still snaps to ⅛ tsp, and 0.119 tsp is a pinch. If nothing fits, round to the finest step: the nearest ⅛ tsp under 1 tbsp (halves round up), otherwise the closest single or compound measure whatever its error. Decimals are never printed for US kitchen volumes. Ties go to the candidate with fewer terms, then the smaller error, then the more commonly owned measure (whole, half, quarter, third, eighth).

Ranges show each end on its own ("1 to 2 cups", the unit named once when both ends share it). Approximate quantities are prefixed "about". To-taste shows "to taste". Zero shows "0 tsp". The result is structured first (at most two terms, each an exact amount and a unit, plus whether it is exact) and the text is rendered from it. Golden rows are in `src/fixtures/kitchen/`.

Settled in issue 53: the tolerances above stay 5% and 3%, and the "never round up by more than 10%" cap is dropped because it can never bind under 3%. A quarter teaspoon scaled by 0.4 (0.1 tsp) shows "a pinch", not ⅛ tsp: ⅛ tsp would be 25% off, and a pinch is how a cook reads that amount. Both are recorded as fixture rows; the tolerance and sublinear curve still need user testing.

## How the ingredient line parser works

`IngredientLineParser.Parse` (C#) and `parseIngredientLine` (TypeScript) read one free-text line into an exact quantity (or range), a unit, the food text and a note. The original text is always kept and never changed. There is no AI and no network. Golden rows are in `src/fixtures/kitchen/parse/`.

- **Amounts** are read exactly: whole numbers, mixed numbers (`1 1/2`), fractions, unicode fractions (`½`, `1½`, `1 ½`), and decimals with a point (`0.5`, `.5`). A decimal comma (`1,5`) is not read, because a comma starts the note; such a line is unparseable. A zero denominator is unparseable.
- **Ranges** use `-`, `–`, `—` or `to` (any case), with or without spaces. A range whose high end is below its low end is unparseable, never reordered. A whole number, a hyphen with no spaces and a proper fraction (or a fraction glyph) is a mixed number, not a range: `1-1/2 cups` is exactly 3/2 and `2-3/4 tsp` is 11/4. `1-2`, `1 - 1/2`, `1/2-3/4` and `1-3/2` stay ranges.
- **Sizes.** A number joined to a word by a hyphen is a size, not a quantity: `2-inch piece ginger` has no quantity and the food is the text as written. A food never starts with a dash; such a line is unparseable.
- **Units** come from the engine's own unit table, by name, plural, abbreviation and case (`T` is a tablespoon, `t` a teaspoon). A unit must be a whole word and may be attached to the number (`250ml`). A word that is not a known unit, such as `cloves` or `sticks`, stays in the food. The unit systems have no `cup-us-legal` or `cup-metric` spelling, so those are never produced.
- **Food and note.** The food is the text up to the first comma or parenthesis; the rest is the note, with a wholly parenthesised note unwrapped. `to taste` at the end of the food moves to the note. A leading `of` after the unit is dropped. The food keeps its case.
- **Package sizes.** `1 (14 oz) can tomatoes` is a quantity of 1 with no unit, the food `tomatoes`, and the note `14 oz can`. A size in parentheses after any quantity or unit goes to the note, and a following package word (can, jar, package, bottle, box, bag, carton, tin) joins it. Linking the size to a package is the food master's job.
- **No quantity.** `salt to taste` has no quantity: food `salt`, note `to taste`. Approximate prefixes such as `about` are not read.
- **Unreadable.** Empty text, text with no food (`2 cups`, `½`, `???`) and the cases above return the original text and nothing else. The parser never throws.
- Units for unitless foods are not inferred, and nothing is linked to a food master here.

Metric volume under one US tablespoon (3 tsp, 14.787 mL) is shown in teaspoons, as the US view shows it; from a tablespoon up it rounds to 1 mL steps up to 30 mL, then 5 mL to 100 mL, 10 mL to 250 mL, 25 mL above, litres past 1000 mL. Grams: 1 g to 10 g, 5 g to 100 g, 10 g to 500 g, 25 g above, kg past 1000 g.

Settled in issue 54. A view is a unit system (US or metric) in which a quantity is shown: it converts within its dimension, then rounds for that system. Stored quantities never change, and volume is never turned into weight here. One entry point, `QuantityDisplay.Display(quantity, view, tolerance)`, picks the rule by dimension and system. The TypeScript port (issue 56) has the same entry point, `displayQuantity(quantity, view, tolerance)`, and passes the same fixture rows.

The weight view ([ADR 0047](../decisions/0047-weight-view.md), issue 198) is a third way to show a recipe, not a unit system. `WeightViewDisplay.Display(quantity, estimate, scale)` (C#) and `weightViewAmount` (TypeScript) show a line in this order: a stated weight as the metric view shows it, unmarked; a volume under one US tablespoon after scaling as the metric view shows it (a pinch of salt is not 1 g); the API's estimated weight, scaled by the exact factor and shown as a metric weight with a leading `~` (a range with one `~`); anything else as the metric view shows it. The browser does not weigh lines: it scales the `weight` the API gave (the estimate is linear in the amount). The golden rows are `src/fixtures/kitchen/weight-view/weight-view.json`.

- **Metric.** A volume under one US tablespoon (3 tsp, 14.787 mL, exclusive: exactly a tablespoon is not under it) is shown in teaspoons whatever unit it is stored in, so 5 mL stored shows `1 tsp` and 10 mL shows `2 tsp`. The path is the US teaspoon display with the view's tolerance, limited to teaspoon measures: no tablespoon or cup terms, so 14 mL shows `2⅞ tsp` and 14.7 mL shows `3 tsp`. At 1 tbsp and above the rules below apply unchanged (1 tbsp shows `15 mL`). Weights are unchanged. A range shows each end as it would show alone (`½ tsp to 20 mL`). Zero stays `0 mL`. From a tablespoon up, the band comes from the exact amount. The amount rounds to the nearest step, halves up. A rounded value of 1000 or more is shown in litres or kilograms, so 1000 mL is `1 L`. Below half a gram is "a pinch", and so is a volume under 1/8 tsp that is not within tolerance of 1/8 tsp. Litres and kilograms keep the 25 step and print up to three decimals with trailing zeros dropped (`1.5 L`, `1.25 kg`, `1.025 L`). The no-decimals rule applies to US volumes, weights and counts, not to litres and kilograms.
- **US weight.** Under 1 oz the step is ¼ oz, from 1 oz to 1 lb it is ½ oz, and from 1 lb whole ounces. Amounts that land on a quarter pound, and exact thirds of a pound, show in pounds with a fraction (`¾ lb`, `⅓ lb`, `1⅓ lb`), whatever unit the recipe used, so 8 oz shows as `½ lb`. Other amounts under a pound show ounces (`5 oz`), and above a pound show pounds plus ounces (`1 lb + 5 oz`). Under 1/8 oz is "a pinch". Tolerance does not apply to weights.
- **Counts.** A quantity with no unit is a count. It rounds to the nearest half, halves up (a quarter becomes a half, 1⅓ becomes 1½), never to zero for a nonzero amount, and is marked not exact. Kitchen does not know the food, so the plan's "1–2 eggs" for Discrete foods is applied later from the food's scale mode. The noun comes from the food as a singular and plural pair given at text rendering: singular for amounts above 0 up to and including 1, plural otherwise (`1 clove`, `½ clove`, `1½ cloves`, `0 cloves`). A range takes its noun from the high end. The structured result holds no noun.
- Ranges, "about", "to taste" and zero behave as for US volumes. Zero shows as `0 mL`, `0 g`, `0 oz` or `0`.

```
Display(q, food, prefs):
  if q.kind == ToTaste: return "to taste"
  if q.dim == Count: return FormatCount(q, food)
  if WantsWeight(q, food, prefs) and density known: q = ToMass(q, density)
  if q.dim == Mass:   return SnapMetric(q)
  base = ToBase(q); tol = TolFor(food.class)
  for c in Candidates(prefs.system, base):         // single measures
      if |c - base| / base <= tol: best = argmin(cost(c))
  if best: return Render(best)
  for (a, b) in Compounds(base, maxTerms = 2):     // exact tsp arithmetic
      if within tol: best = argmin(error, terms)
  if best: return Render(best)
  if base < 1/8 tsp: return "a pinch"
  return Render(RoundToFinestStep(base))
```

Worked examples (US customary):

| Recipe amount | Scale | Exact result | Displayed | Note |
|---|---|---|---|---|
| 1½ tsp | ×2 | 3 tsp | 1 tbsp | promotion |
| 2 tbsp | ×2 | 4 tbsp | ¼ cup | promotion |
| ¾ cup | ×½ | 3/8 cup = 6 tbsp | ¼ cup + 2 tbsp | compound, exact |
| 18 tbsp | ×1 | 16 + 2 tbsp | 1 cup + 2 tbsp | compound, exact |
| 0.72 cup | ×1 | 0.72 cup | ¾ cup | error 4.2%, within 5% |
| ⅓ cup | ×3 | 1 cup | 1 cup | never "0.99" |
| 4 tsp | ×1 | 1⅓ tbsp | 1 tbsp + 1 tsp | compound, exact |
| ¼ tsp | ×0.4 | 0.1 tsp | a pinch | below ⅛ tsp |
| 3 eggs | ×½ | 1½ eggs | 1–2 eggs | Discrete; note "use 1 egg and a splash, or weigh ~75 g" |
| 1 cup AP flour | ×1½ | 1½ cups | 180 g | weight view, 120 g per cup, marked as estimate if density is not verified |

## Invariants

What the engine guarantees, for every non-negative amount and factor. Generated-case tests assert each line (see Testing approach). Where a rule has a fallback, the fallback has its own bound, and the bound is part of the guarantee.

**Exact arithmetic.**

- Scaling by `a` then `b` gives exactly the stored quantity that scaling by `a x b` gives, so the display is identical. Scaling by 1 changes nothing. Scaling by 0 shows zero at every end.
- Converting to another unit of the same dimension and back returns the original quantity exactly. The unit a recipe was written in never changes how it is shown.

**Shape of every display.**

- At most two terms, the larger unit first and the units different. A term is above zero; zero shows as one exact zero term, and a pinch has none.
- US volume uses cup, tbsp and tsp; US weight uses lb and oz; metric uses mL and L, g and kg; counts have no unit. Only litres and kilograms print a decimal point, and only when the amount is not whole.
- The text is a rendering of the terms and reads back to exactly them. Showing the same quantity twice gives the same result.
- A range shows each end as that end would show alone.

**Accuracy, by display path.** `x` is the exact amount at one end.

- *US volume, tolerance `t`.* A measure people own is used when it is within `t` of `x`. Otherwise one of three named fallbacks applies.
  - Under 1/8 tsp, when 1/8 tsp itself is not within `t` of `x`: "a pinch".
  - From 1/8 tsp to under 1 tbsp: the nearest 1/8 tsp, within 1/16 tsp of `x`. The result may be within tolerance by luck and still not be a measure people own (17/6 tsp shows 2⅞ tsp).
  - From 1 tbsp up: the nearest single or compound measure. The gap between neighbouring measures is at most 3 tsp, so the error is at most 1½ tsp and at most 1/11 of `x` (the worst case is 5½ tsp, between 5 and 6). This bound does not depend on `t`, and the error can exceed `t`: ⅓ cup is 5.9% from 17 tsp, so 17 tsp shows ¼ cup + 1½ tbsp.
- *Metric.* A volume under 1 tbsp follows the US teaspoon rule above, teaspoon measures only, with tolerance. Otherwise the band comes from `x` (volume: 1 mL to 30, 5 to 100, 10 to 250, 25 above; mass: 1 g to 10, 5 to 100, 10 to 500, 25 above). The shown amount is a multiple of the step and within half a step of `x`. Below half a gram is a pinch. Tolerance applies to volumes under 1 tbsp only.
- *US weight.* Quarter and third pounds show exactly. Otherwise the shown amount is a multiple of the step for `x` (¼ oz under 1 oz, ½ oz to 1 lb, 1 oz above) and within half a step of `x`. Under 1/8 oz is a pinch. Tolerance is ignored.
- *Counts.* A multiple of ½ within ¼ of `x`, except that an amount under ¼ shows ½ (an error of under ½). Never zero for a nonzero amount. The view and tolerance are ignored.
- The exact flag is true exactly when the terms add up to `x`.

**Order and stability.**

- A larger amount never shows smaller, for the same unit, view and tolerance. The one exception: US weights that are an exact third of a pound that is not also a quarter pound (⅓, ⅔, 1⅓ lb and so on). These show exactly, while a slightly larger amount rounds to the nearest half or whole ounce and can show less (5⅓ oz shows ⅓ lb, but 5.25 oz shows 5½ oz). A range whose end is such a weight can show its low end above its high end for the same reason.
- Showing an already shown value again gives the same display for metric amounts in mL, L, g and kg, US weights and counts, and for a single owned US volume measure (in either view). It does not for US compounds or the 1/8 tsp fallback (in either view; a metric `3 tsp` from 14.7 mL shows again as `15 mL`), because tolerance is measured from the new amount (¼ cup + 1½ tbsp is 16½ tsp, which now shows ⅓ cup).

## Data model sketch

Fields only; the schema follows research section 8.

- **Quantity** (value object): `Lo`, `Hi?` (`Rational`), `Kind`, `Unit?`, `Dimension`.
- **Unit:** `Code`, `Dimension`, `System` (US, UK, Metric, AU, Universal), `ToBase` (exact rational to mL or g), `Kind` (spoon, cup, package, pinch), singular and plural names; aliases per locale.
- **Food:** `Name`, `Category`, `Aisle`, `ScaleMode`, `PrefersWeight`, `DefaultUnit`, `FdcId?`, `Density` (rational g/mL, `Source` usda | curated | llm_estimate | household, `Confidence`), aliases.
- **FoodPortion / density row:** `Food`, `PrepForm` (sifted, chopped), `Unit`, `Amount`, `GramWeight`, `Source`, `Confidence`. Keyed on food, prep form and unit, not food alone.
- **FoodPackage:** `Food`, `Unit`, `Size`, `Region`. **FoodUnitWeight:** `Food`, `Descriptor` (large egg, clove), `Grams`.
- **HouseholdDensityOverride:** `Household`, `Food`, `PrepForm`, `Density`, `CreatedAt`.
- **RecipeIngredient:** `RawText`, `Food?`, `Quantity`, `AltQuantities` (parenthetical alternates), `ScaleModeOverride?`, `Optional`, `AnchorEligible`.
- **ScaleRequest** (ephemeral): factor, optional anchor ingredient and amount on hand, system and weight preferences.
- **Substitution** (placeholder): `FromFood`, `ToFood?`, `Ratio`, `Role`, `Caveat`, `Source`, `Status`.

## Behaviour

1. **Promotion.** Given a recipe with 2 tbsp of oil, when the user doubles it, then it shows ¼ cup.
2. **No decimals.** Given 0.72 cup computed from a factor, then the display is ¾ cup, and the stored recipe still holds the original text and exact quantity.
3. **Compound.** Given ¾ cup sugar, when the user halves it, then it shows ¼ cup + 2 tbsp.
4. **Anchor.** Given a recipe wanting 1.5 lb chicken and 1 cup stock, when the user enters 2.3 lb on hand, then the factor is 23/15, shown as "about 1½×" with a choice to snap to 1½×. Stock shows 1½ cups either way (23/15 cup is 2.2% from 1½).
5. **Count bridge.** Given "2 chicken breasts" and an anchor of 2.3 lb, then the typical unit weight bridges the dimensions; with no weight on file the app asks.
6. **Sublinear.** Given 1 tsp salt scaled ×4, then the amount shows with a "taste and adjust" flag and the calculated value is not hidden.
7. **Pan.** Given a 9-inch round pan changed to 9×13, when scale-by-pan is chosen, then the factor is the area ratio, oven temperature is unchanged, and the cook time shows "check doneness early".
8. **Weight view.** Given a recipe with 2 cups all-purpose flour, when Weight is chosen, then it shows `~250 g` (USDA's 125 g per cup, which supersedes this plan's earlier example of 180 g for 1½ cups at 120 g per cup), said in words as "about 250 g, estimated" with a note under the ingredients; at 1½× it shows `~380 g` (375 g in the metric view's 10 g step, halves up). Built in issue 198: the choice is per recipe view, a per-user preference is not.
9. **Household correction.** Given an estimated density, when the user corrects it, then only their household sees the new value, and it applies to all their recipes.
10. **Unit system.** Given an Australian household viewing a US recipe, then tablespoons shown use 20 mL, and the stored original is unchanged; switching the view back restores US measures.

## Testing approach

TUnit throughout; this is the most heavily tested module and has no infrastructure dependencies.

- **Golden tables:** CSV-style inputs (amount, unit, factor, system, food class) to expected strings, covering every example above, plus the research golden cases: 3 tsp to 1 tbsp, ⅓ cup ×3 to 1 cup, ⅓ shown as ⅓ never 0.33. Tables are reviewed like specifications; a change needs a reason.
- **Property tests** (CsCheck 5, Apache-2.0, no dependencies; it generates, shrinks and prints a seed for every failure): one test per invariant above, through the public API only. Inputs are kitchen fractions (halves to eighths, sevenths, large numerators, tiny and huge amounts) in every unit and as counts, all kinds, both views, both tolerances plus 0 and 1/10, and factors such as ⅓, ½, ⅔, 1½, 2, 2½, 3 and 10 beside random ones. US volume monotonicity and bounds also run over a fine grid and every tolerance edge of every owned measure, because random cases rarely land on an edge. Runs are fixed by a default seed and case count so CI repeats exactly; set `KUNGFOOD_PROPERTY_CASES` to run more cases and `KUNGFOOD_PROPERTY_SEED` to replay the seed a failure printed.
- **Cross-checks:** UnitsNet conversions as an oracle for unit factors.
- **Data tests:** every seeded density passes the 0.1 to 2.0 g/mL plausibility check.

## Open questions

- Real behaviour of Paprika, Mela, Crouton, Tandoor, Mealie and NYT Cooking scaling is unverified; test them against the golden cases.
- Whether the 5% and 3% display tolerances feel right in use, and the sublinear curve, are unvalidated; tune with user testing.
- FDC bulk-download schema for `food_portion` is unverified.
- FAO/INFOODS density database licence is unverified.
- Whether King Arthur weight figures may be used even as cross-checks; entries may deviate from NIST.
- Egg and count handling: whether to prefer "1–2 eggs" or a weighed alternative.
- Open Food Facts US coverage on real pantry barcodes.

## Sources

- [Units, scaling, conversion, density research](../research/03-units-scaling.md)
