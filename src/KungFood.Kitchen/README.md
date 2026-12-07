# KungFood.Kitchen

The Kitchen engine: exact quantities, unit conversion within a dimension, and display rounding. It is the authority for quantity maths ([hard rules 4 and 8](../../CLAUDE.md#hard-rules)).

## References

Nothing: no project and no package. The allow-list in `DependencyRules` (`tests/KungFood.Architecture.Tests`) and the package-purity rule enforce it.

## Rules

1. Amounts are `Rational` values, so stored quantities stay exact. Rounding happens only in the display types (`QuantityDisplay`, `UsVolumeDisplay`, `MetricDisplay`, `UsWeightDisplay`, `CountDisplay`).
2. The TypeScript port in [`src/web/src/kitchen/`](../web/src/kitchen/index.ts) must pass the same golden tables as this engine: [`src/fixtures/kitchen/`](../fixtures/kitchen/README.md). Change the fixtures first.

## Where things go

A flat folder, one type per file: `Quantity.cs`, `Rational.cs`, `UsVolumeDisplay.cs`.

## Tests

```
dotnet test --project tests/KungFood.Kitchen.Tests
```
