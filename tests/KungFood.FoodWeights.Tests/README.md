# Food weights tests

Tests of the script in `tools/food-weights` ([ADR 0046](../../doc/decisions/0046-food-weights.md)). No Docker, no download: `Usda/` holds a tiny invented USDA-shaped folder (`food.csv`, `food_portion.csv`, rows made up to cover each case) and `Expected/food-weights.json` is what the script must write for it, byte for byte.

```
dotnet test --project tests/KungFood.FoodWeights.Tests
```

- `BuildingTheWeightsFile`: the output equals the expected file, is the same on a second run and for any order of the mapping, the report counts rows kept and dropped by reason, and the script fails on a missing id, a changed description, a food not in the catalogue and a food mapped twice.
- `ReadingModifiers`: each shape of USDA `modifier` text that is read, and each that is dropped with its reason.
- `ReadingCsv`: quoted fields, doubled quotes and line breaks.
- `TheCheckedInWeights`: the checked-in mapping and weights file agree (every mapping has a food with the same USDA id, ids sorted, line endings). The USDA files themselves are not in the repository, so the script is not rerun here.

To change the expected file after a change to the script, run the tool on `Usda/` with `--mapping` and `--catalogue` files like the ones in `BuildingTheWeightsFile` and `--out Expected/food-weights.json`, and read the diff.
