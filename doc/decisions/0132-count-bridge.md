# 0132: Scale from a weight for a line written as a count or a volume

Date: 2026-12-19. Status: accepted.

## Context

Issue 448, a slice of epic 26, on top of [ADR 0106](0106-scale-from-an-ingredient.md) (scale from what you have, which compared only like with like), [ADR 0047](0047-weight-view.md) (the API's weight for a line, scaled in the browser), [ADR 0130](0130-household-food-weights.md) (a household's own weight) and [the measurement and scaling plan](../plans/04-measurement-and-scaling.md) (scenario 5, the count bridge). A cook with a 2.3 lb pack of chicken and a recipe that says "2 chicken breasts" could not use the dialog.

## Decision

1. **Two more factors in the Kitchen engine.** `AnchorScale.FactorByWeight(line, have, haveUnit, lineGrams)` is `have × haveUnit.ToBase ÷ lineGrams`; `AnchorScale.FactorByEach(line, have, each)` is `have ÷ (line's low end × each)`, with the amount on hand and `each` in one weight unit so nothing converts. Both give nothing for a to-taste line, a line of zero, a line that is itself a weight, an amount on hand of zero or less, and (by weight) a unit that is not a weight or a line weight of zero or less, (by each) a weight of one of zero or less. TypeScript `anchorFactorByWeight` and `anchorFactorByEach` are the ports. The rows are in `src/fixtures/kitchen/anchor/anchor-by-weight.json`, and C# and TypeScript both pass them.
2. **A line with a weight uses it.** When the API gave the line a `weight` (USDA's or the household's), the factor is the amount on hand over the weight's `grams`, exact. A range line uses the low end, `grams`, as a range counts its low end, and the sentence shows that low end. The weight is the line's amount at scale 1, so it is never scaled.
3. **A line with no weight asks.** With no `weight` (no known food, or no portion fits), the dialog shows a field, `What one weighs` for a count or `What 1 cup weighs` for a volume (the line's own unit), with the chosen weight unit as its suffix, read as "Amount you have" is. The factor is the amount on hand over the line's low end times that weight. A bad entry says `Enter a weight above zero, such as 8 or 1/2.`
4. **Unit choices.** A count line offers `count`, `oz`, `lb`, `g` and `kg`, starting on `count`; a volume line offers its volume units as before, then the weight units, starting on the line's own unit; a weight line is unchanged. A count with `count` kept, or a volume unit kept, behaves as before.
5. **The sentence.** With a weight on file: `Scales the recipe by 1½×, taking the recipe's amount as ~150 g.` The weight is shown by `weightViewAmount`, so grams and kilograms read in the metric weight display and ounces and pounds in the US one; a USDA estimate has `~` and the accessible name "about 150 g, estimated", a household weight has neither. When the weight is asked for, the sentence is the usual `Scales the recipe by about 1½× (23/15).` The offer to round, the limit of 100 times and a hundredth, and the buttons are unchanged. A weight that shows as "a pinch" is not used, and the line is asked for as if it had none.
6. **Nothing is stored and nothing changes on the server.** No API, schema or OpenAPI change. The scale applies as any other scale does, on the recipe page and in cook mode.

## Checks

The factor rules: the shared fixture rows, once, in the Kitchen tests and the web Kitchen tests. The unit choices, the field, the sentence and the refusals in the dialog: Vitest.

## Not built

Keeping the weight the dialog asked for as the household's weight; changing a weight on file from the dialog (correct it in the weight view, [ADR 0130](0130-household-food-weights.md)); a count word ("breasts") in place of `count` in the Unit list; showing or remembering which ingredient set the scale; anchor scaling in the shared recipe view, the planner, the shopping list and MCP; pan size.

Added later: pan size is built, see [0133](0133-pan-size.md).
