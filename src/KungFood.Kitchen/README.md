# KungFood.Kitchen

The Kitchen engine: exact quantities, unit conversion within a dimension, display rounding, and parsing an ingredient line. It is the authority for quantity maths ([hard rules 4 and 8](../../CLAUDE.md#hard-rules)).

## References

Nothing: no project and no package. The allow-list in `DependencyRules` (`tests/KungFood.Architecture.Tests`) and the package-purity rule enforce it.

## Rules

1. Amounts are `Rational` values, so stored quantities stay exact. Rounding happens only in the display types (`QuantityDisplay`, `UsVolumeDisplay`, `MetricDisplay`, `UsWeightDisplay`, `CountDisplay`).
2. The TypeScript port in [`src/web/src/kitchen/`](../web/src/kitchen/index.ts) must pass the same golden tables as this engine: [`src/fixtures/kitchen/`](../fixtures/kitchen/README.md). Change the fixtures first.

3. `IngredientLineParser.Parse` reads free text into a `ParsedIngredientLine` (quantity, unit, food, note, and the original text). It uses this engine's `Unit` table and `Rational`, and never throws; unreadable text gives no parts. `IngredientLineParser.Version` names the rules a recipe's provenance records; raise it whenever the parsing rules change. After a count with no unit, `x 400g tins chickpeas` (also `×`, `X`, `2x400g`) is a multiplied pack: the count stays the quantity and the pack (`400g tins`) goes in the note, as `2 (400 g) tins` already did; the app never multiplies it. `1-1/2` is a mixed number, `1-2` a range, and `2-inch` a size (no quantity). `ParseAmount` reads a text that is one amount on its own (`1 1/2`, `½`, `2.5`) into an exact fraction, and `FindUnit` resolves a unit name as the parser reads it; the import's model fallback uses both to turn a model's copied text into numbers, so the model produces none ([ADR 0025](../../doc/decisions/0025-model-fallback-for-imports.md)). The rules are in [the plan](../../doc/plans/04-measurement-and-scaling.md) and the golden rows in `src/fixtures/kitchen/parse/`.

4. `ServingsScale.Factor` gives the exact factor for wanted servings over a yield's amount and refuses a zero or negative amount; `Scale` scales a yield (a range by the same factor) and `Text` shows it as a count. Golden rows: `fixtures/kitchen/servings/` ([ADR 0035](../../doc/decisions/0035-yield-times-and-notes.md)).

## Where things go

A flat folder, one type per file: `Quantity.cs`, `Rational.cs`, `UsVolumeDisplay.cs`.

## Tests

```
dotnet test --project tests/KungFood.Kitchen.Tests
```
