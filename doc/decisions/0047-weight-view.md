# 0047: The weight view shows a recipe in grams, from the API's estimate scaled in the browser, with estimates marked

Date: 2026-12-10. Status: accepted.

## Context

Issue 198, the first slice of the weight view ([issue 26](../plans/04-measurement-and-scaling.md)), after the weights of [ADR 0046](0046-food-weights.md). A cook who weighs ingredients wants grams instead of cups wherever Kung Food can say what a line weighs, and wants to know which grams are averages. Out of scope: correcting a weight per household, a per-user default view, ounces in the weight view (added later: see the addendum), weights in the editor, anchor scaling and scale modes.

## Decision

1. **No port of `FoodWeigher`, and portions are not sent to the browser.** This replaces point 11 of ADR 0046. The API already gives each line's estimated weight for the stored amount (`weight`: `grams`, optional `gramsTo`, exact fractions), and the estimate is linear in the amount, so the web app multiplies the API's grams (and `gramsTo`) by the recipe's exact scale factor, the same rational factor it applies to quantities, including the servings path, and shows the result. The C# engine stays the authority for what a line weighs (hard rule 8); the browser only scales and displays.
2. **The weight view is a third choice of units.** `UnitView` in the web app is a unit system or `weight`: the control shows US, Metric and Weight. The choice is kept exactly as the other two are (`kf-recipe-view:<recipe id>` in local storage, with the scale; a stored value that is not one of the three falls back to US) and cook mode follows it. `UnitSystem` in the Kitchen engine is unchanged: a unit belongs to a system, and the weight view is a way of showing a line, not a system a unit is in. The JSON-LD download and everything stored are untouched.
3. **The display of a line in the weight view**, in this order, is engine behaviour with golden rows (`src/fixtures/kitchen/weight-view/weight-view.json`, 37 rows) that C# (`WeightViewDisplay`) and TypeScript (`weightViewAmount`) both pass:
   1. A line whose own quantity is a weight shows as the metric view shows it, with no mark. The API gives such a line no `weight`, and one passed anyway is ignored.
   2. A line whose quantity is a volume under one US tablespoon after scaling shows as the metric view shows it, with no weight, so a pinch of salt is not shown as 1 g. The threshold is the metric view's: 3 tsp (14.787 mL) is exclusive, exactly one tablespoon is weighed. For a range the high end decides. Scaling can cross the boundary in either direction.
   3. When the API gave a weight, the grams, scaled, shown by the metric weight display (g, then kg from 1000, the same bands and halves-up rounding as any metric weight), prefixed with `~`; a range is a range with one `~` (`~6 to 9 g`, `~900 g to 1.1 kg`).
   4. Otherwise (no weight, a count of something unknown, to taste) it shows as the metric view shows it.
   One addition the brief did not name: an estimate that would show as "a pinch" (under half a gram after scaling) is not shown, and the line falls to rule 4, because `~a pinch` says nothing.
4. **Rounding is the metric view's.** The issue's example "1½× of 2 cups of flour is ~375 g" shows `~380 g`, because 375 g is in the 10 g band and rounds halves up as every metric weight does. No rounding rule was written for this view. The exact grams are `Rational` values to the last step.
5. **Estimates are marked in text and in words.** The `~` is part of the amount text. An estimated amount is an element with `role="img"` and an accessible name in words, "about 250 g, estimated", so a screen reader never gets a bare `~`. The ingredient list in the weight view carries one visible note under it when at least one line is an estimate: "~ marks an estimate from USDA average weights." There is no per-line badge and no information in a tooltip. (Added later: see [0086](0086-ingredients-first-and-one-line-editor.md): the note is behind an info button beside Units, not under the list.) Hooks: `[data-weight-estimate]` on the estimated amount (the same element as `[data-amount]`) and `[data-weight-note]` on the note; the Weight choice is found as the Units radio labelled "Weight", like US and Metric. Added later: see [0130](0130-household-food-weights.md): a household's own weight has no `~` and no "estimated", and the note shows only while a line is still a USDA estimate.
6. **Cook mode follows the view.** The step's linked ingredients, the inline amounts and the ingredient sheet use the same amounts, the same marks and the same note.
7. **Offline.** The kept copy of a recipe is the API's recipe as it was read, so it already holds `weight`. The web app reads `weight` into the ingredient (`recipeFromApi.ts`), so a recipe opened before shows its weights offline. A recipe kept on a device before this change has no weights until it is opened online again, and its Weight view then shows what the Metric view shows.
8. **No API or contract change.** The OpenAPI golden and the generated client are unchanged.

## Checks

- `tests/KungFood.Kitchen.Tests`: the weight view golden rows, and that a line with no estimate shows exactly as the metric view does.
- `src/web/src/kitchen/fixtures.test.ts`: the same rows in TypeScript.
- Vitest: the view kept and restored; the weight read from the API (and absent in a recipe cached before); the recipe page and cook mode showing weights, marks, the note, the fallback lines, scaling by factor and by servings, and the offline copy.
- `tests/KungFood.Acceptance`: one journey, `WeightView.feature`.

## Addendum: ounces and pounds (issue 304)

The cook who weighs in ounces chooses grams or ounces in the weight view. Points 1 to 8 stand except where this says otherwise.

1. **The choice.** The Weight view shows a second control, "Weight in" with Grams and Ounces, only while the Weight view is chosen. It is kept with the scale and units in `kf-recipe-view:<recipe id>` as `weightUnit` (`g` or `oz`). A value kept before this change has no `weightUnit`, and an absent or unknown one reads as grams, so an old `weight` view still shows grams. Cook mode follows it. The Weight choice, `[data-amount]`, `[data-weight-estimate]` and `[data-weight-note]` are as before.
2. **Ounces use the US view's weight display.** The exact grams are divided by the engine's exact ounce factor (`Unit.Ounce.ToBase`) and shown by `UsWeightDisplay`: quarter ounces under 1 oz, half ounces to 1 lb, whole ounces above, a quarter pound or exact third of a pound as pounds, otherwise pounds and ounces (`~9 oz`, `~1 lb + 2 oz`). No rounding rule is new. The `~` and the words ("about 9 ounces, estimated", "about 1 pound + 2 ounces, estimated") and the note are as for grams; a range is a range with one `~`.
3. **Fallbacks in ounces mode.** A line whose own quantity is a weight shows as the US view shows it, with no mark (200 g is `7 oz`, 8 oz is `½ lb`). The under-a-tablespoon and no-weight lines also show as the US view shows them (`½ tsp`, `1 cup`, `3`), since "as the metric view shows it" meant the view of the chosen units. An estimate that would show as "a pinch" in ounces (under 1/8 oz, 3.5 g) is not shown and the line falls to the US view, as one under half a gram does in grams. As in grams, only the low end of a range is checked, and a range whose ends round alike reads `~¼ to ¼ oz`.
4. **Engine.** `WeightViewDisplay.Display` takes the units (`UnitSystem.Metric` for grams, the default, or `Us` for ounces) and `weightViewAmount` the same. `src/fixtures/kitchen/weight-view/weight-view-ounces.json` holds the ounce rows, marked `"view": "us"`, passed by both. The shopping list, the API and the stored recipe are unchanged.
